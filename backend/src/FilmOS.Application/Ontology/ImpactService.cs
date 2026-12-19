using FilmOS.Application.Common;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Integrations.Fountain;
using FilmOS.Narrative;
using FilmOS.Ontology.Impact;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Ontology;

public sealed record SceneChangePreviewRequest(Guid SceneId, string? ProposedHeading, List<string>? ChangedFields, int? MaxDepth);

public sealed record SceneDiff(Guid SceneId, string Title, string Change, IReadOnlyList<string> ChangedFields, string? OldHeading, string? NewHeading,
    int? OldOrdinal, int? NewOrdinal);

public sealed record ImpactItemDto(Guid ObjectId, string ObjectType, string Title, string Class, int Depth, double Confidence, string Reason,
    IReadOnlyList<ImpactStep> Path);

public sealed record ImpactPreviewDto(IReadOnlyList<SceneDiff> Diff, IReadOnlyList<ImpactItemDto> Impacted, bool Truncated, int MaxDepth,
    IReadOnlyList<string> Unknowns);

/// <summary>PreviewRevisionImpact (spec §18): read-only, never mutates source records.</summary>
public sealed class ImpactService(FilmOsDbContext db, ProjectAccess access, ObjectDirectory directory)
{
    private static readonly ImpactAnalyzer Analyzer = new(DefaultImpactRules.All);

    public async Task<ImpactPreviewDto> PreviewSceneChangeAsync(Guid projectId, SceneChangePreviewRequest req, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var scene = await db.Scenes.AsNoTracking().FirstOrDefaultAsync(s => s.ProjectId == projectId && s.Id == req.SceneId, ct) ?? throw new NotFoundException("Scene", req.SceneId);
        var fields = new HashSet<string>(req.ChangedFields ?? [], StringComparer.Ordinal);
        if (req.ProposedHeading is { } h && h.Trim() != scene.Heading)
        {
            fields.Add("heading");
            var a = SceneExtractor.ParseHeading(scene.Heading ?? "");
            var b = SceneExtractor.ParseHeading(h);
            if (a.Setting != b.Setting) fields.Add("setting");
            if (!string.Equals(a.Location, b.Location, StringComparison.OrdinalIgnoreCase)) fields.Add("location");
            if (!string.Equals(a.TimeOfDay, b.TimeOfDay, StringComparison.OrdinalIgnoreCase)) fields.Add("timeOfDay");
        }
        var diff = new SceneDiff(scene.Id, scene.Title, "proposed", fields.ToList(), scene.Heading, req.ProposedHeading ?? scene.Heading, null, null);
        return await AnalyzeAsync(projectId, [diff], fields, req.MaxDepth ?? 3, ct);
    }

    /// <summary>Semantic diff between a screenplay revision and its parent, then impact traversal.</summary>
    public async Task<ImpactPreviewDto> PreviewRevisionAsync(Guid projectId, Guid revisionId, int? maxDepth, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var rev = await db.ScreenplayRevisions.AsNoTracking().FirstOrDefaultAsync(r => r.ProjectId == projectId && r.Id == revisionId, ct) ?? throw new NotFoundException("Screenplay revision", revisionId);
        var current = await db.SceneRevisions.AsNoTracking().Where(r => r.ScreenplayRevisionId == revisionId).OrderBy(r => r.Ordinal).ToListAsync(ct);
        var parent = rev.ParentId is null ? [] : await db.SceneRevisions.AsNoTracking().Where(r => r.ScreenplayRevisionId == rev.ParentId).OrderBy(r => r.Ordinal).ToListAsync(ct);
        var titles = await db.Scenes.AsNoTracking().Where(s => s.ProjectId == projectId).ToDictionaryAsync(s => s.Id, s => s.Title, ct);

        var diffs = new List<SceneDiff>();
        var allFields = new HashSet<string>();
        var before = parent.GroupBy(p => p.SceneId).ToDictionary(g => g.Key, g => g.First());
        var after = current.GroupBy(p => p.SceneId).ToDictionary(g => g.Key, g => g.First());
        foreach (var c in after.Values)
        {
            var title = titles.GetValueOrDefault(c.SceneId, c.Heading);
            if (!before.TryGetValue(c.SceneId, out var p))
            {
                diffs.Add(new SceneDiff(c.SceneId, title, "new", ["heading", "blocks"], null, c.Heading, null, c.Ordinal));
                continue;
            }
            var f = new List<string>();
            if (p.Heading != c.Heading)
            {
                f.Add("heading");
                var a = SceneExtractor.ParseHeading(p.Heading);
                var b = SceneExtractor.ParseHeading(c.Heading);
                if (a.Setting != b.Setting) f.Add("setting");
                if (!string.Equals(a.Location, b.Location, StringComparison.OrdinalIgnoreCase)) f.Add("location");
                if (!string.Equals(a.TimeOfDay, b.TimeOfDay, StringComparison.OrdinalIgnoreCase)) f.Add("timeOfDay");
            }
            if (p.Fingerprint != c.Fingerprint) f.Add("blocks");
            if (!p.Characters.OrderBy(x => x).SequenceEqual(c.Characters.OrderBy(x => x))) f.Add("characters");
            var moved = parent.IndexOf(p) != current.IndexOf(c);
            if (f.Count == 0 && !moved) continue;
            diffs.Add(new SceneDiff(c.SceneId, title, f.Count == 0 ? "moved" : moved ? "modified_and_moved" : "modified", f, p.Heading, c.Heading, p.Ordinal, c.Ordinal));
            foreach (var x in f) allFields.Add(x);
        }
        foreach (var p in before.Values.Where(p => !after.ContainsKey(p.SceneId)))
            diffs.Add(new SceneDiff(p.SceneId, titles.GetValueOrDefault(p.SceneId, p.Heading), "missing", [], p.Heading, null, p.Ordinal, null));

        var changedOnly = diffs.Where(d => d.Change is "modified" or "modified_and_moved" or "missing").ToList();
        var result = await AnalyzeAsync(projectId, changedOnly, allFields, maxDepth ?? 3, ct);
        return result with { Diff = diffs };
    }

    private async Task<ImpactPreviewDto> AnalyzeAsync(Guid projectId, List<SceneDiff> diffs, IReadOnlySet<string> fields, int maxDepth, CancellationToken ct)
    {
        maxDepth = Math.Clamp(maxDepth, 1, 4);
        var changed = diffs.ToDictionary(d => d.SceneId, _ => ObjectType.Scene);
        var report = await Analyzer.AnalyzeAsync(changed, fields, (frontier, token) => LoadEdgesAsync(projectId, frontier, token), maxDepth, 500, ct);
        var titles = await directory.TitlesAsync(projectId, report.Impacted.Select(i => i.ObjectId).ToList(), ct);
        var impacted = report.Impacted.Select(i => new ImpactItemDto(i.ObjectId, i.ObjectType.ToString(), titles.GetValueOrDefault(i.ObjectId, i.ObjectId.ToString()),
            i.Class.ToString(), i.Depth, i.Confidence, i.Reason, i.Path)).ToList();

        // Spec §38: do not fabricate. Say what is unknown because the data is absent.
        var unknowns = new List<string>();
        var hasRequirements = await db.OntologyObjects.AnyAsync(o => o.ProjectId == projectId && o.ObjectType == ObjectType.Requirement, ct);
        if (!hasRequirements) unknowns.Add("No production requirements exist yet; the impact on schedule, budget and resources is unknown, not zero.");
        var hasShots = await db.OntologyObjects.AnyAsync(o => o.ProjectId == projectId && o.ObjectType == ObjectType.Shot, ct);
        if (!hasShots) unknowns.Add("No shot plans exist yet; the impact on coverage is unknown.");
        return new ImpactPreviewDto(diffs, impacted, report.Truncated, maxDepth, unknowns);
    }

    private async Task<IReadOnlyList<ImpactEdge>> LoadEdgesAsync(Guid projectId, IReadOnlyCollection<Guid> frontier, CancellationToken ct)
    {
        var ids = frontier.ToList();
        var rels = await db.Relations.AsNoTracking()
            .Where(r => r.ProjectId == projectId && (r.Status == RelationStatus.Asserted || r.Status == RelationStatus.Proposed) &&
                        (ids.Contains(r.SourceId) || ids.Contains(r.TargetId)))
            .Select(r => new ImpactEdge(r.Id, r.Type, r.SourceId, r.TargetId, r.SourceType, r.TargetType))
            .ToListAsync(ct);
        var placements = await db.NarrativeItems.AsNoTracking()
            .Where(i => i.ProjectId == projectId && i.SceneId != null && ids.Contains(i.SceneId!.Value))
            .Select(i => new ImpactEdge(i.Id, DefaultImpactRules.Places, i.Id, i.SceneId!.Value, ObjectType.NarrativeItem, ObjectType.Scene))
            .ToListAsync(ct);
        return [.. rels, .. placements];
    }
}
