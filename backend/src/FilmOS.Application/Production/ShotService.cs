using System.Globalization;
using System.Text;
using FilmOS.Application.Common;
using FilmOS.Application.Narrative;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;
using FilmOS.Production;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Production;

internal static class ProjectQuery
{
    /// <summary>Loads a project-scoped row or throws 404; the project filter is never optional.</summary>
    public static async Task<T> GetAsync<T>(this IQueryable<T> q, Guid projectId, Guid id, string what, CancellationToken ct) where T : class =>
        await q.FirstOrDefaultAsync(x => EF.Property<Guid>(x, "ProjectId") == projectId && EF.Property<Guid>(x, "Id") == id, ct)
        ?? throw new NotFoundException(what, id);

    public static string Csv(IEnumerable<IEnumerable<object?>> rows)
    {
        var sb = new StringBuilder();
        foreach (var row in rows)
        {
            sb.AppendJoin(',', row.Select(v =>
            {
                var s = v?.ToString() ?? "";
                // Neutralise spreadsheet formula injection while preserving valid negative numeric literals (e.g. -500.00).
                var isNegativeNumber = s.Length > 1 && s[0] == '-' &&
                    decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _);
                if (s.Length > 0 && "=+-@".Contains(s[0]) && !isNegativeNumber) s = "'" + s;
                return s.Contains('"') || s.Contains(',') || s.Contains('\n') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
            }));
            sb.Append("\r\n");
        }
        return sb.ToString();
    }
}

public sealed record ShotDto(Guid Id, Guid SceneId, string? SceneNumber, string? SceneHeading, string Number, int Ordinal, string Description,
    string? Size, string? Angle, string? Movement, string? Lens, string? Purpose, IReadOnlyList<string> Subjects, int? EstimatedSetupMinutes,
    int? EstimatedDurationSeconds, string Status, string? Notes, IReadOnlyList<StoryboardFrame> Frames, int TakeCount, int CircledTakes, long Version);

public sealed record UpsertShotRequest(Guid? SceneId, string? Number, string? Description, string? Size, string? Angle, string? Movement, string? Lens,
    string? Purpose, List<string>? Subjects, int? EstimatedSetupMinutes, int? EstimatedDurationSeconds, ShotStatus? Status, string? Notes,
    List<StoryboardFrame>? Frames, long? ExpectedVersion);

public sealed record MoveShotRequest(Guid? AfterShotId, long? ExpectedVersion);

public sealed record SceneCoverageDto(Guid SceneId, string? SceneNumber, string Title, string? Heading, int PageEighths, int ShotCount, int ApprovedShots,
    int SetupMinutes, int StoryboardFrames, int Takes, int CircledTakes, bool Retired);

/// <summary>Director's Studio (spec §11 shot planning, §15 Shot): coverage plans and storyboards linked to scenes.</summary>
public sealed class ShotService(OntologyWriter w, ProjectAccess access, RelationService relations)
{
    private FilmOsDbContext Db => w.Db;

    public async Task<IReadOnlyList<ShotDto>> ListAsync(Guid projectId, Guid? sceneId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Db.Shots.AsNoTracking().Where(s => s.ProjectId == projectId);
        if (sceneId is { } sid) q = q.Where(s => s.SceneId == sid);
        var shots = await q.ToListAsync(ct);
        return await ToDtosAsync(projectId, shots, ct);
    }

    public async Task<ShotDto> GetAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var shot = await Db.Shots.AsNoTracking().GetAsync(projectId, id, "Shot", ct);
        return (await ToDtosAsync(projectId, [shot], ct))[0];
    }

    public async Task<ShotDto> CreateAsync(Guid projectId, UpsertShotRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var sceneId = req.SceneId ?? throw new DomainValidationException("scene_required", "A shot belongs to a scene.");
        var scene = await Db.Scenes.AsNoTracking().GetAsync(projectId, sceneId, "Scene", ct);
        var siblings = await Db.Shots.Where(s => s.SceneId == sceneId).Select(s => new { s.Ordinal, s.Number }).ToListAsync(ct);
        var ordinal = siblings.Count == 0 ? 1 : siblings.Max(s => s.Ordinal) + 1;
        var shot = w.Register(new Shot
        {
            ProjectId = projectId,
            SceneId = sceneId,
            Ordinal = ordinal,
            Number = string.IsNullOrWhiteSpace(req.Number) ? NextNumber(scene.SceneNumber, siblings.Select(s => s.Number).ToHashSet()) : Guard.Required(req.Number, "number", 16),
            Description = Guard.Required(req.Description, "description", 2000),
        });
        Apply(shot, req);
        relations.Stage(projectId, RelationTypes.CoveredBy, sceneId, ObjectType.Scene, shot.Id, ObjectType.Shot, RelationStrength.Strict, Origin.User, null);
        w.Audit(projectId, "shot.created", shot.Id, ObjectType.Shot, new { shot.Number, sceneId });
        w.Emit("ShotPlanned", projectId, shot.Id, shot.Version, new { sceneId });
        await w.SaveAsync(ct);
        return await GetAsync(projectId, shot.Id, ct);
    }

    public async Task<ShotDto> UpdateAsync(Guid projectId, Guid id, UpsertShotRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var shot = await Db.Shots.GetAsync(projectId, id, "Shot", ct);
        Guard.ExpectVersion("Shot", req.ExpectedVersion, shot.Version);
        if (req.SceneId is { } sid && sid != shot.SceneId)
            throw new DomainValidationException("scene_immutable", "Move coverage by planning a new shot in the other scene; takes stay attached to this one.");
        if (req.Number is not null) shot.Number = Guard.Required(req.Number, "number", 16);
        if (req.Description is not null) shot.Description = Guard.Required(req.Description, "description", 2000);
        var wasOmitted = shot.Status == ShotStatus.Omitted;
        Apply(shot, req);
        if (shot.Status == ShotStatus.Omitted != wasOmitted) await w.SetRetiredAsync(projectId, id, shot.Status == ShotStatus.Omitted, ct);
        w.Audit(projectId, "shot.updated", id, ObjectType.Shot, req with { Frames = null });
        w.Emit("ShotChanged", projectId, id, shot.Version + 1);
        await w.SaveAsync(ct);
        return await GetAsync(projectId, id, ct);
    }

    public async Task<IReadOnlyList<ShotDto>> MoveAsync(Guid projectId, Guid id, MoveShotRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var shot = await Db.Shots.GetAsync(projectId, id, "Shot", ct);
        Guard.ExpectVersion("Shot", req.ExpectedVersion, shot.Version);
        var siblings = await Db.Shots.Where(s => s.SceneId == shot.SceneId).OrderBy(s => s.Ordinal).ToListAsync(ct);
        siblings.Remove(shot);
        var at = req.AfterShotId is { } after ? siblings.FindIndex(s => s.Id == after) + 1 : 0;
        if (req.AfterShotId is not null && at == 0) throw new NotFoundException("Shot", req.AfterShotId.Value);
        siblings.Insert(at, shot);
        for (var i = 0; i < siblings.Count; i++) siblings[i].Ordinal = i + 1;
        w.Audit(projectId, "shot.moved", id, ObjectType.Shot, new { req.AfterShotId });
        await w.SaveAsync(ct);
        return await ToDtosAsync(projectId, siblings, ct);
    }

    public async Task<IReadOnlyList<SceneCoverageDto>> CoverageAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var scenes = await Db.Scenes.AsNoTracking().Where(s => s.ProjectId == projectId && s.Status != SceneStatus.Provisional).ToListAsync(ct);
        var shots = await Db.Shots.AsNoTracking().Where(s => s.ProjectId == projectId && s.Status != ShotStatus.Omitted).ToListAsync(ct);
        var takes = await Db.Takes.AsNoTracking().Where(t => t.ProjectId == projectId).GroupBy(t => t.SceneId)
            .Select(g => new { g.Key, N = g.Count(), C = g.Count(t => t.Status == TakeStatus.Circled) }).ToDictionaryAsync(g => g.Key, ct);
        var pages = await PageEighthsAsync(Db, projectId, ct);
        return scenes.OrderBy(s => SortKey(s.SceneNumber)).ThenBy(s => s.Title).Select(s =>
        {
            var mine = shots.Where(x => x.SceneId == s.Id).ToList();
            var t = takes.GetValueOrDefault(s.Id);
            return new SceneCoverageDto(s.Id, s.SceneNumber, s.Title, s.Heading, pages.GetValueOrDefault(s.Id), mine.Count,
                mine.Count(x => x.Status is ShotStatus.Approved or ShotStatus.Scheduled or ShotStatus.Shot),
                mine.Sum(x => x.EstimatedSetupMinutes ?? 0), mine.Sum(x => x.Frames.Count), t?.N ?? 0, t?.C ?? 0, s.Status == SceneStatus.Retired);
        }).ToList();
    }

    public async Task<string> ShotListCsvAsync(Guid projectId, CancellationToken ct)
    {
        var shots = await ListAsync(projectId, null, ct);
        var rows = new List<IEnumerable<object?>> { new object?[] { "Scene", "Shot", "Size", "Angle", "Movement", "Lens", "Purpose", "Description", "Subjects", "Setup (min)", "Est. duration (s)", "Status", "Notes" } };
        rows.AddRange(shots.Select(s => new object?[] { s.SceneNumber, s.Number, s.Size, s.Angle, s.Movement, s.Lens, s.Purpose, s.Description,
            string.Join("; ", s.Subjects), s.EstimatedSetupMinutes, s.EstimatedDurationSeconds, s.Status, s.Notes }));
        return ProjectQuery.Csv(rows);
    }

    /// <summary>Latest-revision page length per scene, in eighths.</summary>
    internal static async Task<Dictionary<Guid, int>> PageEighthsAsync(FilmOsDbContext db, Guid projectId, CancellationToken ct)
    {
        var latest = await db.Scenes.AsNoTracking().Where(s => s.ProjectId == projectId && s.LatestRevisionId != null)
            .Select(s => new { s.Id, Rev = s.LatestRevisionId!.Value }).ToListAsync(ct);
        // Scene.LatestRevisionId names the screenplay revision; the scene's text is the SceneRevision row for (that revision, scene).
        var revIds = latest.Select(l => l.Rev).Distinct().ToList();
        var blocks = (await db.SceneRevisions.AsNoTracking().Where(r => revIds.Contains(r.ScreenplayRevisionId)).Select(r => new { r.ScreenplayRevisionId, r.SceneId, r.Ordinal, r.Blocks }).ToListAsync(ct))
            .GroupBy(r => (r.ScreenplayRevisionId, r.SceneId))
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Ordinal).First().Blocks);
        return latest.Where(l => blocks.ContainsKey((l.Rev, l.Id))).ToDictionary(l => l.Id, l => ScriptMetrics.PageEighths(blocks[(l.Rev, l.Id)]));
    }

    internal static (int, string) SortKey(string? sceneNumber)
    {
        if (string.IsNullOrEmpty(sceneNumber)) return (int.MaxValue, "");
        var digits = new string(sceneNumber.TakeWhile(char.IsDigit).ToArray());
        return (int.TryParse(digits, out var n) ? n : int.MaxValue, sceneNumber[digits.Length..]);
    }

    private static readonly Dictionary<string, string> CanonicalSizes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EWS"] = "EWS", ["WS"] = "WS", ["MWS"] = "MWS", ["MS"] = "MS", ["MCU"] = "MCU",
        ["CU"] = "CU", ["ECU"] = "ECU", ["Insert"] = "Insert", ["2-shot"] = "2-shot", ["OTS"] = "OTS", ["POV"] = "POV",
    };

    private static string? NormalizeSize(string s)
    {
        var t = Trim(s, 16);
        return t is null ? null : CanonicalSizes.TryGetValue(t, out var canonical) ? canonical : t;
    }

    private static void Apply(Shot shot, UpsertShotRequest req)
    {
        if (req.Size is not null) shot.Size = NormalizeSize(req.Size);
        if (req.Angle is not null) shot.Angle = Trim(req.Angle, 64);
        if (req.Movement is not null) shot.Movement = Trim(req.Movement, 64);
        if (req.Lens is not null) shot.Lens = Trim(req.Lens, 32);
        if (req.Purpose is not null) shot.Purpose = Guard.Optional(req.Purpose, "purpose", 32);
        if (req.Subjects is not null) shot.Subjects = req.Subjects.Select(s => s.Trim()).Where(s => s.Length > 0).Distinct().Take(30).ToList();
        if (req.EstimatedSetupMinutes is { } m) shot.EstimatedSetupMinutes = m >= 0 ? m : throw new DomainValidationException("invalid_setup", "Setup minutes cannot be negative.");
        if (req.EstimatedDurationSeconds is { } d) shot.EstimatedDurationSeconds = d >= 0 ? d : throw new DomainValidationException("invalid_duration", "Duration cannot be negative.");
        if (req.Status is not null) shot.Status = req.Status.Value;
        if (req.Notes is not null) shot.Notes = Guard.Optional(req.Notes, "notes", 4000);
        if (req.Frames is not null)
        {
            if (req.Frames.Count > 60) throw new DomainValidationException("too_many_frames", "A shot is limited to 60 storyboard frames.");
            foreach (var f in req.Frames)
                if (f.ImageUrl is { } u && !(Uri.TryCreate(u, UriKind.Absolute, out var uri) && (uri.Scheme == "https" || uri.Scheme == "http")))
                    throw new DomainValidationException("invalid_image_url", "Storyboard images must be http(s) URLs.");
            shot.Frames = req.Frames.Select(f => f with { Id = string.IsNullOrWhiteSpace(f.Id) ? Guid.NewGuid().ToString("N")[..8] : f.Id, Caption = f.Caption.Trim() }).ToList();
        }
    }

    private static string? Trim(string s, int max) { var t = s.Trim(); return t.Length == 0 ? null : t.Length > max ? t[..max] : t; }

    private static string NextNumber(string? sceneNumber, HashSet<string> taken)
    {
        var prefix = sceneNumber ?? "";
        for (var c = 'A'; c <= 'Z'; c++)
            if (!taken.Contains(prefix + c)) return prefix + c;
        for (var i = 1; ; i++)
            if (!taken.Contains($"{prefix}{i}")) return $"{prefix}{i}";
    }

    private async Task<IReadOnlyList<ShotDto>> ToDtosAsync(Guid projectId, IReadOnlyList<Shot> shots, CancellationToken ct)
    {
        var sceneIds = shots.Select(s => s.SceneId).Distinct().ToList();
        var scenes = await Db.Scenes.AsNoTracking().Where(s => sceneIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var ids = shots.Select(s => s.Id).ToList();
        var takes = await Db.Takes.AsNoTracking().Where(t => ids.Contains(t.ShotId)).GroupBy(t => t.ShotId)
            .Select(g => new { g.Key, N = g.Count(), C = g.Count(t => t.Status == TakeStatus.Circled) }).ToDictionaryAsync(g => g.Key, ct);
        return shots
            .OrderBy(s => SortKey(scenes.GetValueOrDefault(s.SceneId)?.SceneNumber)).ThenBy(s => s.Ordinal)
            .Select(s =>
            {
                var sc = scenes.GetValueOrDefault(s.SceneId);
                var t = takes.GetValueOrDefault(s.Id);
                return new ShotDto(s.Id, s.SceneId, sc?.SceneNumber, sc?.Heading, s.Number, s.Ordinal, s.Description, s.Size, s.Angle, s.Movement, s.Lens,
                    s.Purpose, s.Subjects, s.EstimatedSetupMinutes, s.EstimatedDurationSeconds, s.Status.ToString(), s.Notes, s.Frames, t?.N ?? 0, t?.C ?? 0, s.Version);
            }).ToList();
    }
}
