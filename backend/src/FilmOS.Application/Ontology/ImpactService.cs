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

public sealed record ObjectChangePreviewRequest(Guid ObjectId, string? ChangeKind, List<string>? ChangedFields, int? MaxDepth);

public sealed record SceneDiff(Guid SceneId, string Title, string Change, IReadOnlyList<string> ChangedFields, string? OldHeading, string? NewHeading,
    int? OldOrdinal, int? NewOrdinal);

public sealed record ImpactItemDto(Guid ObjectId, string ObjectType, string Title, string Class, int Depth, double Confidence, string Reason,
    IReadOnlyList<ImpactStep> Path);

public sealed record OperationalImpactDto(string Area, string Item, string Detail, Guid? SceneId);

public sealed record ImpactPreviewDto(IReadOnlyList<SceneDiff> Diff, IReadOnlyList<ImpactItemDto> Impacted, bool Truncated, int MaxDepth,
    IReadOnlyList<string> Unknowns, IReadOnlyList<OperationalImpactDto>? Operational = null);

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
        return await AnalyzeAsync(projectId, [diff], req.MaxDepth ?? 3, ct);
    }

    /// <summary>Simulate a change (e.g. retirement, removal, reschedule) on any registered ontology object.</summary>
    public async Task<ImpactPreviewDto> PreviewObjectChangeAsync(Guid projectId, ObjectChangePreviewRequest req, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var reg = await db.OntologyObjects.AsNoTracking().FirstOrDefaultAsync(o => o.ProjectId == projectId && o.Id == req.ObjectId, ct)
                  ?? throw new NotFoundException("Object", req.ObjectId);
        var summaries = await directory.SummariesAsync(projectId, [req.ObjectId], ct);
        if (!summaries.TryGetValue(req.ObjectId, out var summary)) throw new NotFoundException("Object", req.ObjectId);
        var fields = new HashSet<string>(req.ChangedFields ?? [req.ChangeKind ?? "status"], StringComparer.Ordinal);
        var maxDepth = Math.Clamp(req.MaxDepth ?? 3, 1, 4);
        var changed = new Dictionary<Guid, (ObjectType Type, IReadOnlySet<string> ChangedFields)>
        {
            [req.ObjectId] = (reg.ObjectType, fields),
        };
        var report = await Analyzer.AnalyzeAsync(changed, (frontier, token) => LoadEdgesAsync(projectId, frontier, token), maxDepth, 500, ct);
        var titles = await ResolveTitlesAsync(projectId, report.Impacted, ct);
        var impacted = report.Impacted.Select(i => new ImpactItemDto(i.ObjectId, i.ObjectType.ToString(), titles.GetValueOrDefault(i.ObjectId, i.ObjectId.ToString()),
            i.Class.ToString(), i.Depth, i.Confidence, i.Reason, i.Path)).ToList();
        var affectedSceneDiffs = new List<SceneDiff>();
        if (reg.ObjectType == ObjectType.Scene)
            affectedSceneDiffs.Add(new SceneDiff(req.ObjectId, summary.Title, req.ChangeKind ?? "proposed", fields.ToList(), summary.Subtitle, null, null, null));
        else
        {
            foreach (var sc in impacted.Where(i => i.ObjectType == nameof(ObjectType.Scene)))
                affectedSceneDiffs.Add(new SceneDiff(sc.ObjectId, sc.Title, "indirect", fields.ToList(), null, null, null, null));
        }
        var unknowns = await UnknownsAsync(projectId, ct);
        return new ImpactPreviewDto(
            [new SceneDiff(req.ObjectId, $"{summary.Type}: {summary.Title}", req.ChangeKind ?? "proposed", fields.ToList(), summary.Subtitle, null, null, null)],
            impacted, report.Truncated, maxDepth, unknowns, await OperationalAsync(projectId, affectedSceneDiffs, ct));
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
        }
        foreach (var p in before.Values.Where(p => !after.ContainsKey(p.SceneId)))
            diffs.Add(new SceneDiff(p.SceneId, titles.GetValueOrDefault(p.SceneId, p.Heading), "missing", ["status"], p.Heading, null, p.Ordinal, null));

        var changedOnly = diffs.Where(d => d.Change is "modified" or "modified_and_moved" or "missing").ToList();
        var result = await AnalyzeAsync(projectId, changedOnly, maxDepth ?? 3, ct);
        return result with { Diff = diffs };
    }

    private async Task<ImpactPreviewDto> AnalyzeAsync(Guid projectId, List<SceneDiff> diffs, int maxDepth, CancellationToken ct)
    {
        maxDepth = Math.Clamp(maxDepth, 1, 4);
        var changed = new Dictionary<Guid, (ObjectType Type, IReadOnlySet<string> ChangedFields)>();
        foreach (var d in diffs)
        {
            var set = new HashSet<string>(d.ChangedFields, StringComparer.Ordinal);
            if (changed.TryGetValue(d.SceneId, out var prev))
            {
                var merged = new HashSet<string>(prev.ChangedFields, StringComparer.Ordinal);
                merged.UnionWith(set);
                changed[d.SceneId] = (ObjectType.Scene, merged);
            }
            else changed[d.SceneId] = (ObjectType.Scene, set);
        }
        var report = await Analyzer.AnalyzeAsync(changed, (frontier, token) => LoadEdgesAsync(projectId, frontier, token), maxDepth, 500, ct);
        var titles = await ResolveTitlesAsync(projectId, report.Impacted, ct);
        var impacted = report.Impacted.Select(i => new ImpactItemDto(i.ObjectId, i.ObjectType.ToString(), titles.GetValueOrDefault(i.ObjectId, i.ObjectId.ToString()),
            i.Class.ToString(), i.Depth, i.Confidence, i.Reason, i.Path)).ToList();

        var unknowns = await UnknownsAsync(projectId, ct);
        return new ImpactPreviewDto(diffs, impacted, report.Truncated, maxDepth, unknowns, await OperationalAsync(projectId, diffs, ct));
    }

    private async Task<Dictionary<Guid, string>> ResolveTitlesAsync(Guid projectId, IReadOnlyList<ImpactedObject> impacted, CancellationToken ct)
    {
        var nonClipIds = impacted.Where(i => i.ObjectType != ObjectType.Clip).Select(i => i.ObjectId).ToList();
        var titles = nonClipIds.Count > 0 ? await directory.TitlesAsync(projectId, nonClipIds, ct) : new Dictionary<Guid, string>();
        var clipIds = impacted.Where(i => i.ObjectType == ObjectType.Clip).Select(i => i.ObjectId).Distinct().ToList();
        if (clipIds.Count > 0)
        {
            var clipTitles = await (from c in db.EditorialClips.AsNoTracking()
                                    where c.ProjectId == projectId && clipIds.Contains(c.Id)
                                    join s in db.EditorialSequences.AsNoTracking() on c.SequenceId equals s.Id
                                    select new { c.Id, Title = $"{c.Label} ({s.Name} · {c.TrackId})" })
                .ToDictionaryAsync(x => x.Id, x => x.Title, ct);
            foreach (var kv in clipTitles) titles[kv.Key] = kv.Value;
        }
        return titles;
    }

    private async Task<List<string>> UnknownsAsync(Guid projectId, CancellationToken ct)
    {
        // Spec §38: do not fabricate. Say what is unknown because the data is absent.
        var unknowns = new List<string>();
        var hasRequirements = await db.OntologyObjects.AnyAsync(o => o.ProjectId == projectId && o.ObjectType == ObjectType.Requirement, ct);
        if (!hasRequirements) unknowns.Add("No production requirements exist yet; the impact on schedule, budget and resources is unknown, not zero.");
        var hasShots = await db.OntologyObjects.AnyAsync(o => o.ProjectId == projectId && o.ObjectType == ObjectType.Shot, ct);
        if (!hasShots) unknowns.Add("No shot plans exist yet; the impact on coverage is unknown.");
        return unknowns;
    }

    /// <summary>Planned production work touching the changed scenes: schedule strips, issued call sheets, budget lines, takes, cuts.</summary>
    private async Task<IReadOnlyList<OperationalImpactDto>> OperationalAsync(Guid projectId, List<SceneDiff> diffs, CancellationToken ct)
    {
        var ids = diffs.Select(d => d.SceneId).ToList();
        if (ids.Count == 0) return [];
        var title = diffs.ToDictionary(d => d.SceneId, d => d.Title);
        var result = new List<OperationalImpactDto>();
        var work = await (from x in db.ScheduledWorks.AsNoTracking()
                          where x.ProjectId == projectId && ids.Contains(x.SceneId)
                          join d in db.ShootingDays on x.ShootingDayId equals d.Id
                          join v in db.ScheduleVersions on x.ScheduleVersionId equals v.Id
                          select new { x.SceneId, d.Id, d.DayNumber, d.Date, v.Label, State = v.State, x.Status }).ToListAsync(ct);
        var dayIds = work.Select(w => w.Id).ToList();
        var issued = await db.CallSheets.AsNoTracking().Where(c => dayIds.Contains(c.ShootingDayId) && c.Status == FilmOS.Production.CallSheetStatus.Issued)
            .Select(c => new { c.ShootingDayId, c.RevisionNumber }).ToListAsync(ct);
        foreach (var w in work)
        {
            result.Add(new("schedule", $"{title[w.SceneId]}", $"Day {w.DayNumber} ({w.Date:MMM d}) in {w.Label} [{w.State}], strip {w.Status}", w.SceneId));
            foreach (var c in issued.Where(c => c.ShootingDayId == w.Id))
                result.Add(new("call_sheet", $"Day {w.DayNumber} call sheet rev {c.RevisionNumber}", "Issued call sheet includes this scene; reissue may be needed.", w.SceneId));
        }
        foreach (var b in await (from l in db.BudgetLines.AsNoTracking()
                                 where l.ProjectId == projectId && l.SceneId != null && ids.Contains(l.SceneId!.Value)
                                 join bu in db.Budgets on l.BudgetId equals bu.Id
                                 select new { l.SceneId, l.AccountCode, l.Description, bu.Name }).ToListAsync(ct))
            result.Add(new("budget", $"{b.AccountCode} {b.Description}", $"Scene-linked line in {b.Name}", b.SceneId));
        foreach (var t in await db.Takes.AsNoTracking().Where(t => t.ProjectId == projectId && ids.Contains(t.SceneId)).GroupBy(t => t.SceneId)
                     .Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct))
            result.Add(new("takes", title[t.Key], $"{t.N} take(s) already recorded; a reshoot may be needed.", t.Key));
        foreach (var c in await (from c in db.EditorialClips.AsNoTracking()
                                 where c.ProjectId == projectId && c.SourceObjectId != null && ids.Contains(c.SourceObjectId!.Value)
                                 join s in db.EditorialSequences on c.SequenceId equals s.Id
                                 group c by new { c.SourceObjectId, s.Name } into g
                                 select new { g.Key.SourceObjectId, g.Key.Name, N = g.Count() }).ToListAsync(ct))
            result.Add(new("editorial", title[c.SourceObjectId!.Value], $"{c.N} clip(s) in PreCut sequence {c.Name}", c.SourceObjectId));
        return result;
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
        var clipRows = await db.EditorialClips.AsNoTracking()
            .Where(c => c.ProjectId == projectId && c.SourceObjectId != null && ids.Contains(c.SourceObjectId!.Value) &&
                        (c.SourceType == nameof(ObjectType.Scene) || c.SourceType == nameof(ObjectType.Shot)))
            .Select(c => new { c.Id, SourceId = c.SourceObjectId!.Value, c.SourceType })
            .ToListAsync(ct);
        var clipEdges = clipRows.Select(c => new ImpactEdge(
            c.Id,
            DefaultImpactRules.ClipUses,
            c.Id,
            c.SourceId,
            ObjectType.Clip,
            c.SourceType == nameof(ObjectType.Shot) ? ObjectType.Shot : ObjectType.Scene)).ToList();
        return [.. rels, .. placements, .. clipEdges];
    }
}
