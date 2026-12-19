using FilmOS.Application.Common;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Projects;

public sealed record UserDto(Guid Id, string DisplayName, string? Email);

public sealed record ProjectDto(
    Guid Id, string Title, string Format, string TimeZone, string FrameRate, string? Logline,
    string Mode, bool AiEnabled, Guid OwnerId, string MyRole, long Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    Guid? DefaultNarrativeVersionId);

public sealed record CreateProjectRequest(string Title, string? Format, string? TimeZone, string? Logline, int? FrameRateNumerator, int? FrameRateDenominator);

public sealed record UpdateProjectRequest(string? Title, string? Format, string? TimeZone, string? Logline, bool? AiEnabled, long? ExpectedVersion);

public sealed record MemberDto(Guid UserId, string DisplayName, string? Email, string Role);

public sealed record AddMemberRequest(Guid? UserId, string? Email, ProjectRole Role);

public sealed class UserService(FilmOsDbContext db, IClock clock)
{
    /// <summary>Development-only user creation (ADR-0005).</summary>
    public async Task<UserDto> CreateDevUserAsync(string displayName, string? email, CancellationToken ct)
    {
        var name = Guard.Required(displayName, "displayName", 200);
        var normalizedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        if (normalizedEmail is not null)
        {
            var existing = await db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);
            if (existing is not null) return new UserDto(existing.Id, existing.DisplayName, existing.Email);
        }
        var user = new UserAccount { DisplayName = name, Email = normalizedEmail, CreatedAt = clock.UtcNow };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return new UserDto(user.Id, user.DisplayName, user.Email);
    }

    public async Task<UserDto?> GetAsync(Guid id, CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => new UserDto(u.Id, u.DisplayName, u.Email)).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<UserDto>> ListDevUsersAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking().OrderBy(u => u.CreatedAt).Take(100).Select(u => new UserDto(u.Id, u.DisplayName, u.Email)).ToListAsync(ct);
}

public sealed class ProjectService(OntologyWriter w, ProjectAccess access, RequestContext ctx)
{
    private FilmOsDbContext Db => w.Db;

    public async Task<ProjectDto> CreateAsync(CreateProjectRequest req, CancellationToken ct)
    {
        var user = ctx.RequireUser();
        if (!await Db.Users.AnyAsync(u => u.Id == user, ct)) throw new UnauthenticatedException();
        var tz = string.IsNullOrWhiteSpace(req.TimeZone) ? "UTC" : req.TimeZone.Trim();
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(tz, out _))
            throw new DomainValidationException("invalid_timezone", $"Unknown time zone '{tz}'.");
        var project = new Project
        {
            Title = Guard.Required(req.Title, "title", 300),
            Format = string.IsNullOrWhiteSpace(req.Format) ? "feature" : req.Format.Trim().ToLowerInvariant(),
            TimeZone = tz,
            Logline = Guard.Optional(req.Logline, "logline", 1000),
            FrameRateNumerator = req.FrameRateNumerator ?? 24,
            FrameRateDenominator = req.FrameRateDenominator ?? 1,
            OwnerId = user,
        };
        if (project.FrameRateNumerator <= 0 || project.FrameRateDenominator <= 0)
            throw new DomainValidationException("invalid_frame_rate", "Frame rate must be positive.");
        Db.Projects.Add(project);
        Db.ProjectMembers.Add(new ProjectMember { ProjectId = project.Id, UserId = user, Role = ProjectRole.Owner, AddedAt = w.Now });

        // Every project starts with one draft narrative version so that capture → outline needs no setup.
        var main = w.Register(new NarrativeVersion { ProjectId = project.Id, Label = "Main", AuthorId = user });
        Db.CanvasLayouts.Add(new CanvasLayout { ProjectId = project.Id, Name = "Main canvas" });
        w.Audit(project.Id, "project.created", changes: new { project.Title });
        w.Emit("ProjectCreated", project.Id, payload: new { project.Id });
        await w.SaveAsync(ct);
        return ToDto(project, ProjectRole.Owner, main.Id);
    }

    public async Task<IReadOnlyList<ProjectDto>> ListMineAsync(CancellationToken ct)
    {
        var user = ctx.RequireUser();
        var rows = await (from m in Db.ProjectMembers.AsNoTracking()
                          join p in Db.Projects.AsNoTracking() on m.ProjectId equals p.Id
                          where m.UserId == user && !p.Archived
                          orderby p.UpdatedAt descending
                          select new { p, m.Role }).ToListAsync(ct);
        var ids = rows.Select(r => r.p.Id).ToList();
        var defaults = await DefaultVersionsAsync(ids, ct);
        return rows.Select(r => ToDto(r.p, r.Role, defaults.GetValueOrDefault(r.p.Id))).ToList();
    }

    public async Task<ProjectDto> GetAsync(Guid id, CancellationToken ct)
    {
        var role = await access.ReadAsync(id, ct);
        var p = await Db.Projects.AsNoTracking().FirstAsync(x => x.Id == id, ct);
        var defaults = await DefaultVersionsAsync([id], ct);
        return ToDto(p, role, defaults.GetValueOrDefault(id));
    }

    public async Task<ProjectDto> UpdateAsync(Guid id, UpdateProjectRequest req, CancellationToken ct)
    {
        var role = await access.RequireAsync(id, ProjectRole.Owner, ct);
        var p = await Db.Projects.FirstAsync(x => x.Id == id, ct);
        Guard.ExpectVersion("Project", req.ExpectedVersion, p.Version);
        if (req.Title is not null) p.Title = Guard.Required(req.Title, "title", 300);
        if (req.Format is not null) p.Format = Guard.Required(req.Format, "format", 48).ToLowerInvariant();
        if (req.TimeZone is not null)
        {
            if (!TimeZoneInfo.TryFindSystemTimeZoneById(req.TimeZone, out _))
                throw new DomainValidationException("invalid_timezone", $"Unknown time zone '{req.TimeZone}'.");
            p.TimeZone = req.TimeZone;
        }
        if (req.Logline is not null) p.Logline = Guard.Optional(req.Logline, "logline", 1000);
        if (req.AiEnabled is not null) p.AiEnabled = req.AiEnabled.Value;
        w.Audit(id, "project.updated", changes: req);
        await w.SaveAsync(ct);
        var defaults = await DefaultVersionsAsync([id], ct);
        return ToDto(p, role, defaults.GetValueOrDefault(id));
    }

    public async Task<IReadOnlyList<MemberDto>> ListMembersAsync(Guid id, CancellationToken ct)
    {
        await access.ReadAsync(id, ct);
        return await (from m in Db.ProjectMembers.AsNoTracking()
                      join u in Db.Users.AsNoTracking() on m.UserId equals u.Id
                      where m.ProjectId == id
                      orderby m.AddedAt
                      select new MemberDto(u.Id, u.DisplayName, u.Email, m.Role.ToString())).ToListAsync(ct);
    }

    public async Task<MemberDto> AddMemberAsync(Guid id, AddMemberRequest req, CancellationToken ct)
    {
        await access.RequireAsync(id, ProjectRole.Owner, ct);
        var user = req.UserId is { } uid
            ? await Db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct)
            : await Db.Users.FirstOrDefaultAsync(u => u.Email == (req.Email ?? "").Trim().ToLowerInvariant(), ct);
        if (user is null) throw new NotFoundException("User");
        var existing = await Db.ProjectMembers.FirstOrDefaultAsync(m => m.ProjectId == id && m.UserId == user.Id, ct);
        if (existing is null)
            Db.ProjectMembers.Add(new ProjectMember { ProjectId = id, UserId = user.Id, Role = req.Role, AddedAt = w.Now });
        else
            existing.Role = req.Role;
        w.Audit(id, "project.member_set", changes: new { userId = user.Id, role = req.Role.ToString() });
        await w.SaveAsync(ct);
        return new MemberDto(user.Id, user.DisplayName, user.Email, req.Role.ToString());
    }

    public async Task RemoveMemberAsync(Guid id, Guid userId, CancellationToken ct)
    {
        await access.RequireAsync(id, ProjectRole.Owner, ct);
        var project = await Db.Projects.FirstAsync(p => p.Id == id, ct);
        if (project.OwnerId == userId) throw new DomainValidationException("owner_required", "The project owner cannot be removed.");
        var m = await Db.ProjectMembers.FirstOrDefaultAsync(x => x.ProjectId == id && x.UserId == userId, ct)
                ?? throw new NotFoundException("Member", userId);
        Db.ProjectMembers.Remove(m);
        w.Audit(id, "project.member_removed", changes: new { userId });
        await w.SaveAsync(ct);
    }

    private async Task<Dictionary<Guid, Guid>> DefaultVersionsAsync(List<Guid> projectIds, CancellationToken ct)
    {
        var versions = await Db.NarrativeVersions.AsNoTracking()
            .Where(v => projectIds.Contains(v.ProjectId) && v.State != NarrativeVersionState.Archived && v.Visibility == Visibility.Project)
            .OrderBy(v => v.CreatedAt)
            .Select(v => new { v.ProjectId, v.Id })
            .ToListAsync(ct);
        return versions.GroupBy(v => v.ProjectId).ToDictionary(g => g.Key, g => g.First().Id);
    }

    private static ProjectDto ToDto(Project p, ProjectRole role, Guid? defaultVersion) =>
        new(p.Id, p.Title, p.Format, p.TimeZone, $"{p.FrameRateNumerator}/{p.FrameRateDenominator}", p.Logline,
            p.Mode.ToString(), p.AiEnabled, p.OwnerId, role.ToString(), p.Version, p.CreatedAt, p.UpdatedAt,
            defaultVersion == Guid.Empty ? null : defaultVersion);
}
