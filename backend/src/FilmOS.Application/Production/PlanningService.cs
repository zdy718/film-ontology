using FilmOS.Application.Common;
using FilmOS.Application.Narrative;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;
using FilmOS.Production;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Production;

public sealed record ResourceDto(Guid Id, string Category, string Name, string? Department, string? Role, Guid? CharacterId, string? CharacterName,
    string? Contact, string? Address, string? Unit, decimal? Rate, string? Currency, string Status, string? Notes, bool RestrictedVisible, long Version);

public sealed record UpsertResourceRequest(ResourceCategory? Category, string? Name, string? Department, string? Role, Guid? CharacterId, string? Contact,
    string? Address, string? Unit, decimal? Rate, string? Currency, ResourceStatus? Status, string? Notes, bool ClearRate = false, long? ExpectedVersion = null);

public sealed record AllocationDto(Guid Id, Guid ResourceId, string ResourceName, int Quantity, string? Notes);

public sealed record RequirementDto(Guid Id, Guid? SceneId, string? SceneNumber, string? SceneTitle, Guid? ShotId, string Category, string Name, int Quantity,
    string? Notes, string ReviewState, string Origin, IReadOnlyList<AllocationDto> Allocations, long Version);

public sealed record UpsertRequirementRequest(Guid? SceneId, Guid? ShotId, ResourceCategory? Category, string? Name, int? Quantity, string? Notes,
    ReviewState? ReviewState, long? ExpectedVersion);

public sealed record AllocateRequest(Guid ResourceId, int? Quantity, string? Notes);

public sealed record AvailabilityDto(Guid Id, Guid ResourceId, DateOnly StartDate, DateOnly EndDate, string Status, string? Reason);

public sealed record UpsertAvailabilityRequest(Guid ResourceId, DateOnly StartDate, DateOnly EndDate, AvailabilityStatus Status, string? Reason);

public sealed record BreakdownSceneDto(Guid SceneId, string? SceneNumber, string Title, string? Heading, string? Setting, string? TimeOfDay, string? Summary,
    int PageEighths, string Pages, IReadOnlyList<string> Characters, IReadOnlyList<RequirementDto> Requirements, bool Retired);

public sealed record SuggestResult(int Proposed, IReadOnlyList<RequirementDto> Requirements);

/// <summary>
/// Production Planner, part 1 (spec §11): breakdown requirements, resources and their availability. Requirements describe
/// needs; allocations describe actual assignments. Rates, contacts and availability reasons are restricted fields.
/// </summary>
public sealed class PlanningService(OntologyWriter w, ProjectAccess access, RelationService relations)
{
    private FilmOsDbContext Db => w.Db;

    // ---------- Resources ----------
    public async Task<IReadOnlyList<ResourceDto>> ResourcesAsync(Guid projectId, ResourceCategory? category, CancellationToken ct)
    {
        var role = await access.ReadAsync(projectId, ct);
        var q = Db.Resources.AsNoTracking().Where(r => r.ProjectId == projectId);
        if (category is { } c) q = q.Where(r => r.Category == c);
        var list = await q.OrderBy(r => r.Category).ThenBy(r => r.Name).ToListAsync(ct);
        var chars = await CharacterNamesAsync(projectId, ct);
        return list.Select(r => ToDto(r, chars, role)).ToList();
    }

    public async Task<ResourceDto> CreateResourceAsync(Guid projectId, UpsertResourceRequest req, CancellationToken ct)
    {
        var role = await access.WriteAsync(projectId, ct);
        var r = w.Register(new Resource
        {
            ProjectId = projectId,
            Category = req.Category ?? throw new DomainValidationException("category_required", "Choose a resource category."),
            Name = Guard.Required(req.Name, "name", 300),
        });
        await ApplyAsync(projectId, r, req, ct);
        w.Audit(projectId, "resource.created", r.Id, ObjectType.Resource, new { r.Category, r.Name });
        w.Emit("ResourceCreated", projectId, r.Id, r.Version, new { category = r.Category.ToString() });
        await w.SaveAsync(ct);
        return ToDto(r, await CharacterNamesAsync(projectId, ct), role);
    }

    public async Task<ResourceDto> UpdateResourceAsync(Guid projectId, Guid id, UpsertResourceRequest req, CancellationToken ct)
    {
        var role = await access.WriteAsync(projectId, ct);
        var r = await Db.Resources.GetAsync(projectId, id, "Resource", ct);
        Guard.ExpectVersion("Resource", req.ExpectedVersion, r.Version);
        if (req.Category is not null) r.Category = req.Category.Value;
        if (req.Name is not null) r.Name = Guard.Required(req.Name, "name", 300);
        await ApplyAsync(projectId, r, req, ct);
        // Rates and contacts are restricted: audit that they changed, never their values.
        w.Audit(projectId, "resource.updated", id, ObjectType.Resource, req with { Contact = req.Contact is null ? null : "[changed]", Rate = null });
        w.Emit("ResourceChanged", projectId, id, r.Version + 1);
        await w.SaveAsync(ct);
        return ToDto(r, await CharacterNamesAsync(projectId, ct), role);
    }

    private async Task ApplyAsync(Guid projectId, Resource r, UpsertResourceRequest req, CancellationToken ct)
    {
        if (req.Department is not null) r.Department = Guard.Optional(req.Department, "department", 100);
        if (req.Role is not null) r.Role = Guard.Optional(req.Role, "role", 200);
        if (req.Contact is not null) r.Contact = Guard.Optional(req.Contact, "contact", 500);
        if (req.Address is not null) r.Address = Guard.Optional(req.Address, "address", 500);
        if (req.Unit is not null) r.Unit = Guard.Optional(req.Unit, "unit", 32);
        if (req.ClearRate) r.Rate = null;
        else if (req.Rate is { } rate) r.Rate = rate >= 0 ? rate : throw new DomainValidationException("invalid_rate", "Rates cannot be negative.");
        if (req.Currency is not null) r.Currency = NormalizeCurrency(req.Currency);
        if (req.Status is not null) r.Status = req.Status.Value;
        if (req.Notes is not null) r.Notes = Guard.Optional(req.Notes, "notes", 4000);
        if (req.CharacterId is { } cid && cid != r.CharacterId)
        {
            await Db.Characters.AsNoTracking().GetAsync(projectId, cid, "Character", ct);
            if (r.Category != ResourceCategory.Cast) throw new DomainValidationException("not_cast", "Only cast resources can play a character.");
            r.CharacterId = cid;
            var exists = await Db.Relations.AnyAsync(x => x.ProjectId == projectId && x.Type == RelationTypes.Plays && x.SourceId == r.Id && x.TargetId == cid && x.Status == RelationStatus.Asserted, ct);
            if (!exists) relations.Stage(projectId, RelationTypes.Plays, r.Id, ObjectType.Resource, cid, ObjectType.Character, RelationStrength.Strict, Origin.User, null);
        }
    }

    internal static string NormalizeCurrency(string c)
    {
        var code = c.Trim().ToUpperInvariant();
        return code.Length == 3 && code.All(char.IsAsciiLetterUpper) ? code : throw new DomainValidationException("invalid_currency", "Use a three-letter ISO 4217 currency code.");
    }

    // ---------- Requirements ----------
    public async Task<IReadOnlyList<RequirementDto>> RequirementsAsync(Guid projectId, Guid? sceneId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Db.Requirements.AsNoTracking().Where(r => r.ProjectId == projectId);
        if (sceneId is { } s) q = q.Where(r => r.SceneId == s);
        return await ToDtosAsync(projectId, await q.ToListAsync(ct), ct);
    }

    public async Task<RequirementDto> CreateRequirementAsync(Guid projectId, UpsertRequirementRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        if (req.SceneId is null && req.ShotId is null) throw new DomainValidationException("subject_required", "A requirement belongs to a scene or a shot.");
        Guid? sceneId = req.SceneId;
        if (req.ShotId is { } shotId)
        {
            var shot = await Db.Shots.AsNoTracking().GetAsync(projectId, shotId, "Shot", ct);
            sceneId ??= shot.SceneId;
        }
        if (sceneId is { } sid) await Db.Scenes.AsNoTracking().GetAsync(projectId, sid, "Scene", ct);
        var r = w.Register(new Requirement
        {
            ProjectId = projectId, SceneId = sceneId, ShotId = req.ShotId,
            Category = req.Category ?? throw new DomainValidationException("category_required", "Choose a requirement category."),
            Name = Guard.Required(req.Name, "name", 300),
            Quantity = req.Quantity is > 0 ? req.Quantity.Value : 1,
            Notes = Guard.Optional(req.Notes, "notes", 4000),
            ReviewState = req.ReviewState ?? ReviewState.Confirmed,
        });
        if (req.ShotId is { } sh) relations.Stage(projectId, RelationTypes.Requires, sh, ObjectType.Shot, r.Id, ObjectType.Requirement, RelationStrength.Strict, Origin.User, null);
        else relations.Stage(projectId, RelationTypes.Requires, sceneId!.Value, ObjectType.Scene, r.Id, ObjectType.Requirement, RelationStrength.Strict, Origin.User, null);
        w.Audit(projectId, "requirement.created", r.Id, ObjectType.Requirement, new { r.Category, r.Name, sceneId });
        w.Emit("RequirementCreated", projectId, r.Id, r.Version, new { sceneId });
        await w.SaveAsync(ct);
        return (await ToDtosAsync(projectId, [r], ct))[0];
    }

    public async Task<RequirementDto> UpdateRequirementAsync(Guid projectId, Guid id, UpsertRequirementRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var r = await Db.Requirements.GetAsync(projectId, id, "Requirement", ct);
        Guard.ExpectVersion("Requirement", req.ExpectedVersion, r.Version);
        if (req.Category is not null) r.Category = req.Category.Value;
        if (req.Name is not null) r.Name = Guard.Required(req.Name, "name", 300);
        if (req.Quantity is { } q) r.Quantity = q > 0 ? q : throw new DomainValidationException("invalid_quantity", "Quantity must be at least 1.");
        if (req.Notes is not null) r.Notes = Guard.Optional(req.Notes, "notes", 4000);
        if (req.ReviewState is { } rs && rs != r.ReviewState)
        {
            r.ReviewState = rs;
            await w.SetRetiredAsync(projectId, id, rs == ReviewState.Rejected, ct);
            // A requirement relation proposed by the system becomes asserted only when a person confirms the requirement.
            var link = await Db.Relations.Where(x => x.ProjectId == projectId && x.Type == RelationTypes.Requires && x.TargetId == id).ToListAsync(ct);
            foreach (var l in link) l.Status = rs switch { ReviewState.Confirmed => RelationStatus.Asserted, ReviewState.Rejected => RelationStatus.Rejected, _ => RelationStatus.Proposed };
        }
        w.Audit(projectId, "requirement.updated", id, ObjectType.Requirement, req);
        w.Emit("RequirementChanged", projectId, id, r.Version + 1);
        await w.SaveAsync(ct);
        return (await ToDtosAsync(projectId, [r], ct))[0];
    }

    public async Task<RequirementDto> AllocateAsync(Guid projectId, Guid requirementId, AllocateRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var r = await Db.Requirements.GetAsync(projectId, requirementId, "Requirement", ct);
        var res = await Db.Resources.AsNoTracking().GetAsync(projectId, req.ResourceId, "Resource", ct);
        if (await Db.Allocations.AnyAsync(a => a.RequirementId == requirementId && a.ResourceId == res.Id, ct))
            throw new ConflictException("already_allocated", "This resource is already allocated to the requirement.");
        Db.Allocations.Add(new Allocation { ProjectId = projectId, RequirementId = requirementId, ResourceId = res.Id, Quantity = req.Quantity is > 0 ? req.Quantity.Value : 1, Notes = Guard.Optional(req.Notes, "notes", 1000) });
        relations.Stage(projectId, RelationTypes.FulfilledBy, requirementId, ObjectType.Requirement, res.Id, ObjectType.Resource, RelationStrength.Strict, Origin.User, null);
        w.Audit(projectId, "requirement.allocated", requirementId, ObjectType.Requirement, new { resourceId = res.Id });
        w.Emit("ResourceAllocated", projectId, requirementId, r.Version, new { resourceId = res.Id });
        await w.SaveAsync(ct);
        return (await ToDtosAsync(projectId, [r], ct))[0];
    }

    public async Task<RequirementDto> DeallocateAsync(Guid projectId, Guid requirementId, Guid allocationId, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var r = await Db.Requirements.GetAsync(projectId, requirementId, "Requirement", ct);
        var a = await Db.Allocations.FirstOrDefaultAsync(x => x.ProjectId == projectId && x.Id == allocationId && x.RequirementId == requirementId, ct) ?? throw new NotFoundException("Allocation", allocationId);
        Db.Allocations.Remove(a);
        foreach (var rel in await Db.Relations.Where(x => x.ProjectId == projectId && x.Type == RelationTypes.FulfilledBy && x.SourceId == requirementId && x.TargetId == a.ResourceId && x.Status == RelationStatus.Asserted).ToListAsync(ct))
            rel.Status = RelationStatus.Retired;
        w.Audit(projectId, "requirement.deallocated", requirementId, ObjectType.Requirement, new { a.ResourceId });
        await w.SaveAsync(ct);
        return (await ToDtosAsync(projectId, [r], ct))[0];
    }

    /// <summary>
    /// Deterministic breakdown proposals from the script: one cast requirement per featured character and one location
    /// requirement per scene. They are created as Proposed and are never auto-approved (spec §11 workflow).
    /// </summary>
    public async Task<SuggestResult> SuggestAsync(Guid projectId, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var scenes = await Db.Scenes.AsNoTracking().Where(s => s.ProjectId == projectId && s.Status != SceneStatus.Retired && s.Status != SceneStatus.Provisional).ToListAsync(ct);
        var featured = await FeaturedAsync(projectId, ct);
        var chars = await CharacterNamesAsync(projectId, ct);
        var existing = (await Db.Requirements.AsNoTracking().Where(r => r.ProjectId == projectId && r.SceneId != null).Select(r => new { r.SceneId, r.Category, r.Name }).ToListAsync(ct))
            .Select(x => (x.SceneId!.Value, x.Category, x.Name.ToUpperInvariant())).ToHashSet();
        var created = new List<Requirement>();
        void Propose(Guid sceneId, ResourceCategory cat, string name)
        {
            if (!existing.Add((sceneId, cat, name.ToUpperInvariant()))) return;
            var r = w.Register(new Requirement { ProjectId = projectId, SceneId = sceneId, Category = cat, Name = name, ReviewState = ReviewState.Proposed, Origin = Origin.System });
            relations.Stage(projectId, RelationTypes.Requires, sceneId, ObjectType.Scene, r.Id, ObjectType.Requirement, RelationStrength.Strict, Origin.System, null, RelationStatus.Proposed);
            created.Add(r);
        }
        foreach (var s in scenes)
        {
            foreach (var cid in featured.GetValueOrDefault(s.Id) ?? []) if (chars.TryGetValue(cid, out var n)) Propose(s.Id, ResourceCategory.Cast, n);
            if (!string.IsNullOrWhiteSpace(s.LocationName)) Propose(s.Id, ResourceCategory.Location, s.LocationName!);
        }
        w.Audit(projectId, "breakdown.suggested", null, null, new { proposed = created.Count });
        await w.SaveAsync(ct);
        return new SuggestResult(created.Count, await ToDtosAsync(projectId, created, ct));
    }

    public async Task<IReadOnlyList<BreakdownSceneDto>> BreakdownAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var scenes = await Db.Scenes.AsNoTracking().Where(s => s.ProjectId == projectId && s.Status != SceneStatus.Provisional).ToListAsync(ct);
        var reqs = await ToDtosAsync(projectId, await Db.Requirements.AsNoTracking().Where(r => r.ProjectId == projectId).ToListAsync(ct), ct);
        var featured = await FeaturedAsync(projectId, ct);
        var chars = await CharacterNamesAsync(projectId, ct);
        var pages = await ShotService.PageEighthsAsync(Db, projectId, ct);
        return scenes.OrderBy(s => ShotService.SortKey(s.SceneNumber)).ThenBy(s => s.Title).Select(s =>
        {
            var p = pages.GetValueOrDefault(s.Id);
            return new BreakdownSceneDto(s.Id, s.SceneNumber, s.Title, s.Heading, s.Setting, s.TimeOfDay, s.Summary, p, p == 0 ? "—" : ScriptMetrics.FormatEighths(p),
                (featured.GetValueOrDefault(s.Id) ?? []).Select(c => chars.GetValueOrDefault(c, "?")).OrderBy(n => n).ToList(),
                reqs.Where(r => r.SceneId == s.Id).ToList(), s.Status == SceneStatus.Retired);
        }).ToList();
    }

    public async Task<string> BreakdownCsvAsync(Guid projectId, CancellationToken ct)
    {
        var scenes = await BreakdownAsync(projectId, ct);
        var rows = new List<IEnumerable<object?>>
        {
            new object?[] { "Scene", "Heading", "Setting", "Time", "Pages", "Characters", "Category", "Requirement", "Qty", "Review", "Allocated Resources", "Notes" },
        };
        foreach (var s in scenes)
        {
            if (s.Requirements.Count == 0)
                rows.Add(new object?[] { s.SceneNumber, s.Heading ?? s.Title, s.Setting, s.TimeOfDay, s.Pages, string.Join("; ", s.Characters), "", "", "", "", "", s.Summary });
            foreach (var r in s.Requirements)
                rows.Add(new object?[] { s.SceneNumber, s.Heading ?? s.Title, s.Setting, s.TimeOfDay, s.Pages, string.Join("; ", s.Characters),
                    r.Category, r.Name, r.Quantity, r.ReviewState, string.Join("; ", r.Allocations.Select(a => a.ResourceName)), r.Notes });
        }
        return ProjectQuery.Csv(rows);
    }

    // ---------- Availability ----------
    public async Task<IReadOnlyList<AvailabilityDto>> AvailabilityAsync(Guid projectId, Guid? resourceId, CancellationToken ct)
    {
        var role = await access.ReadAsync(projectId, ct);
        var q = Db.Availabilities.AsNoTracking().Where(a => a.ProjectId == projectId);
        if (resourceId is { } r) q = q.Where(a => a.ResourceId == r);
        return (await q.OrderBy(a => a.StartDate).ToListAsync(ct))
            .Select(a => new AvailabilityDto(a.Id, a.ResourceId, a.StartDate, a.EndDate, a.Status.ToString(), role >= ProjectRole.Editor ? a.Reason : null)).ToList();
    }

    public async Task<AvailabilityDto> AddAvailabilityAsync(Guid projectId, UpsertAvailabilityRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await Db.Resources.AsNoTracking().GetAsync(projectId, req.ResourceId, "Resource", ct);
        if (req.EndDate < req.StartDate) throw new DomainValidationException("invalid_interval", "The end date must be on or after the start date.");
        var a = new Availability { ProjectId = projectId, ResourceId = req.ResourceId, StartDate = req.StartDate, EndDate = req.EndDate, Status = req.Status, Reason = Guard.Optional(req.Reason, "reason", 500) };
        Db.Availabilities.Add(a);
        w.Audit(projectId, "availability.added", req.ResourceId, ObjectType.Resource, new { req.StartDate, req.EndDate, req.Status });
        w.Emit("AvailabilityChanged", projectId, req.ResourceId);
        await w.SaveAsync(ct);
        return new AvailabilityDto(a.Id, a.ResourceId, a.StartDate, a.EndDate, a.Status.ToString(), a.Reason);
    }

    public async Task RemoveAvailabilityAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var a = await Db.Availabilities.GetAsync(projectId, id, "Availability", ct);
        Db.Availabilities.Remove(a);
        w.Audit(projectId, "availability.removed", a.ResourceId, ObjectType.Resource);
        w.Emit("AvailabilityChanged", projectId, a.ResourceId);
        await w.SaveAsync(ct);
    }

    // ---------- helpers ----------
    internal async Task<Dictionary<Guid, string>> CharacterNamesAsync(Guid projectId, CancellationToken ct) =>
        await Db.Characters.AsNoTracking().Where(c => c.ProjectId == projectId).ToDictionaryAsync(c => c.Id, c => c.Name, ct);

    /// <summary>Scene → featured characters, from asserted FEATURES relations.</summary>
    internal async Task<Dictionary<Guid, List<Guid>>> FeaturedAsync(Guid projectId, CancellationToken ct) =>
        (await Db.Relations.AsNoTracking()
            .Where(r => r.ProjectId == projectId && r.Type == RelationTypes.Features && r.Status == RelationStatus.Asserted && r.SourceType == ObjectType.Scene)
            .Select(r => new { r.SourceId, r.TargetId }).ToListAsync(ct))
        .GroupBy(x => x.SourceId).ToDictionary(g => g.Key, g => g.Select(x => x.TargetId).Distinct().ToList());

    private static ResourceDto ToDto(Resource r, Dictionary<Guid, string> chars, ProjectRole role)
    {
        var restricted = role >= ProjectRole.Editor;
        return new ResourceDto(r.Id, r.Category.ToString(), r.Name, r.Department, r.Role, r.CharacterId, r.CharacterId is { } c ? chars.GetValueOrDefault(c) : null,
            restricted ? r.Contact : null, r.Address, r.Unit, restricted ? r.Rate : null, r.Currency, r.Status.ToString(), r.Notes, restricted, r.Version);
    }

    private async Task<IReadOnlyList<RequirementDto>> ToDtosAsync(Guid projectId, IReadOnlyList<Requirement> reqs, CancellationToken ct)
    {
        var ids = reqs.Select(r => r.Id).ToList();
        var allocs = await (from a in Db.Allocations.AsNoTracking()
                            where ids.Contains(a.RequirementId)
                            join res in Db.Resources on a.ResourceId equals res.Id
                            select new { a, res.Name }).ToListAsync(ct);
        var sceneIds = reqs.Where(r => r.SceneId != null).Select(r => r.SceneId!.Value).Distinct().ToList();
        var scenes = await Db.Scenes.AsNoTracking().Where(s => sceneIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        return reqs.OrderBy(r => ShotService.SortKey(r.SceneId is { } sid && scenes.TryGetValue(sid, out var s0) ? s0.SceneNumber : null)).ThenBy(r => r.Category).ThenBy(r => r.Name)
            .Select(r =>
            {
                var sc = r.SceneId is { } sid ? scenes.GetValueOrDefault(sid) : null;
                return new RequirementDto(r.Id, r.SceneId, sc?.SceneNumber, sc?.Title, r.ShotId, r.Category.ToString(), r.Name, r.Quantity, r.Notes, r.ReviewState.ToString(),
                    r.Origin.ToString(), allocs.Where(a => a.a.RequirementId == r.Id).Select(a => new AllocationDto(a.a.Id, a.a.ResourceId, a.Name, a.a.Quantity, a.a.Notes)).ToList(), r.Version);
            }).ToList();
    }
}
