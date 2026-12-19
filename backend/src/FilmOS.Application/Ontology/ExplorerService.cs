using System.Text.Json;
using FilmOS.Application.Common;
using FilmOS.Application.Narrative;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Integrations.Model;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Ontology;

public sealed record ObjectSummary(Guid Id, string Type, string Title, string? Subtitle, string? Status, bool Retired, DateTimeOffset UpdatedAt);

public sealed record LinkView(Guid RelationId, string Type, string Direction, string Label, ObjectSummary Other, string Strength, string Status, string Origin);

public sealed record ObjectDetail(ObjectSummary Summary, JsonElement Fields, IReadOnlyList<LinkView> Links, int ProvenanceCount, IReadOnlyList<AuditView> RecentAudit);

public sealed record AuditView(long Id, string Action, Guid? ActorId, string? ActorName, Guid? ObjectId, string? ObjectType, JsonElement? Changes, string? CorrelationId, DateTimeOffset At);

public sealed record GraphNode(Guid Id, string Type, string Title, string? Status, int Depth);

public sealed record GraphEdge(Guid Id, string Type, Guid Source, Guid Target, string Strength, string Status);

public sealed record GraphDto(Guid Root, IReadOnlyList<GraphNode> Nodes, IReadOnlyList<GraphEdge> Edges, bool Truncated);

public sealed record OverviewDto(Guid ProjectId, IReadOnlyDictionary<string, int> ObjectCounts, int RelationCount, int UnplacedIdeas,
    int OpenReconciliationCases, int NarrativeVersions, int ScreenplayRevisions, ImportRunSummary? LastImport, IReadOnlyList<string> Freshness);

public sealed record ImportRunSummary(Guid Id, string Status, DateTimeOffset StartedAt, string? FileName);

public sealed record ConnectionDto(Guid Id, string ConnectorType, string ConnectorVersion, string Name, string Status,
    int RunCount, DateTimeOffset? LastRunAt, string? LastRunStatus, int BoundObjects, DateTimeOffset CreatedAt);

/// <summary>Resolves typed summaries for any registered object, respecting private-idea visibility.</summary>
public sealed class ObjectDirectory(FilmOsDbContext db, RequestContext ctx)
{
    public async Task<Dictionary<Guid, ObjectSummary>> SummariesAsync(Guid projectId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        if (list.Count == 0) return new Dictionary<Guid, ObjectSummary>();
        var user = ctx.RequireUser();
        var result = new Dictionary<Guid, ObjectSummary>();
        var reg = await db.OntologyObjects.AsNoTracking().Where(o => o.ProjectId == projectId && list.Contains(o.Id)).ToDictionaryAsync(o => o.Id, ct);
        if (reg.Count == 0) return result;
        bool Retired(Guid id) => reg.TryGetValue(id, out var r) && r.Retired;

        // Group IDs by ObjectType so we only query tables actually present in this batch.
        var byType = reg.Values.GroupBy(o => o.ObjectType).ToDictionary(g => g.Key, g => g.Select(o => o.Id).ToList());

        if (byType.TryGetValue(ObjectType.Idea, out var ideaIds))
            foreach (var x in await db.Ideas.AsNoTracking().Where(i => ideaIds.Contains(i.Id) && (i.Visibility == Visibility.Project || i.AuthorId == user)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "Idea", x.Title, x.KindSuggestion, x.Status.ToString(), Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.StoryEvent, out var eventIds))
            foreach (var x in await db.StoryEvents.AsNoTracking().Where(i => eventIds.Contains(i.Id)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "StoryEvent", x.Title, x.EarliestLabel, x.Status.ToString(), Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.Scene, out var sceneIds))
            foreach (var x in await db.Scenes.AsNoTracking().Where(i => sceneIds.Contains(i.Id)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "Scene", x.Title, x.Heading, x.Status.ToString(), Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.Character, out var charIds))
            foreach (var x in await db.Characters.AsNoTracking().Where(i => charIds.Contains(i.Id)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "Character", x.Name, x.Aliases.Count > 0 ? string.Join(", ", x.Aliases) : null, x.Status.ToString(), Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.Sequence, out var seqIds))
            foreach (var x in await db.Sequences.AsNoTracking().Where(i => seqIds.Contains(i.Id)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "Sequence", x.Title, x.Description, null, Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.NarrativeVersion, out var nvIds))
            foreach (var x in await db.NarrativeVersions.AsNoTracking().Where(i => nvIds.Contains(i.Id) && (i.Visibility == Visibility.Project || i.AuthorId == user)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "NarrativeVersion", x.Label, x.Description, x.State.ToString(), Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.ScreenplayRevision, out var srIds))
            foreach (var x in await db.ScreenplayRevisions.AsNoTracking().Where(i => srIds.Contains(i.Id)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "ScreenplayRevision", x.Label, $"{x.SceneCount} scenes · {x.Origin}", null, Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.Shot, out var shotIds))
            foreach (var x in await db.Shots.AsNoTracking().Where(i => shotIds.Contains(i.Id)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "Shot", $"Shot {x.Number}", string.Join(" · ", new[] { x.Size, x.Movement, x.Description }.Where(v => !string.IsNullOrWhiteSpace(v))), x.Status.ToString(), Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.Requirement, out var reqIds))
            foreach (var x in await db.Requirements.AsNoTracking().Where(i => reqIds.Contains(i.Id)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "Requirement", x.Name, x.Quantity > 1 ? $"{x.Category} ×{x.Quantity}" : x.Category.ToString(), x.ReviewState.ToString(), Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.Resource, out var resIds))
            foreach (var x in await db.Resources.AsNoTracking().Where(i => resIds.Contains(i.Id)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "Resource", x.Name, string.Join(" · ", new[] { x.Category.ToString(), x.Department, x.Role }.Where(v => !string.IsNullOrWhiteSpace(v))), x.Status.ToString(), Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.Take, out var takeIds))
            foreach (var x in await db.Takes.AsNoTracking().Where(i => takeIds.Contains(i.Id)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "Take", $"{x.Slate}-{x.TakeNumber}{x.Camera}", x.Notes, x.Status.ToString(), Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.MediaAsset, out var mediaIds))
            foreach (var x in await db.MediaAssets.AsNoTracking().Where(i => mediaIds.Contains(i.Id)).ToListAsync(ct))
                result[x.Id] = new(x.Id, "MediaAsset", x.Name, $"{x.Kind} · v{x.AssetVersion}", x.Status.ToString(), Retired(x.Id), x.UpdatedAt);
        if (byType.TryGetValue(ObjectType.NarrativeItem, out var niIds))
        {
            var items = await (from i in db.NarrativeItems.AsNoTracking()
                               where niIds.Contains(i.Id)
                               join v in db.NarrativeVersions on i.NarrativeVersionId equals v.Id
                               join s in db.Scenes on i.SceneId equals s.Id into sj
                               from s in sj.DefaultIfEmpty()
                               where v.Visibility == Visibility.Project || v.AuthorId == user
                               select new { i, v.Label, SceneTitle = (string?)s.Title }).ToListAsync(ct);
            foreach (var x in items)
                result[x.i.Id] = new(x.i.Id, "NarrativeItem", x.i.Label ?? x.SceneTitle ?? "Occurrence", $"in {x.Label}", null, false, x.i.UpdatedAt);
        }
        return result;
    }

    public async Task<Dictionary<Guid, string>> TitlesAsync(Guid projectId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        (await SummariesAsync(projectId, ids, ct)).ToDictionary(kv => kv.Key, kv => kv.Value.Title);
}

/// <summary>Read models for the minimal Master Ontology Studio (spec §38 MVP scope). Tables first; the graph is optional.</summary>
public sealed class ExplorerService(FilmOsDbContext db, IProjectAuthorizer access, ObjectDirectory directory, RequestContext ctx)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ObjectSummary>> SearchAsync(Guid projectId, string? q, ObjectType? type, int limit, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        limit = Math.Clamp(limit, 1, 500);
        var regQuery = db.OntologyObjects.AsNoTracking().Where(o => o.ProjectId == projectId && o.ObjectType != ObjectType.NarrativeItem);
        if (type is { } t) regQuery = regQuery.Where(o => o.ObjectType == t);
        var ids = await regQuery.OrderByDescending(o => o.CreatedAt).Select(o => o.Id).Take(5000).ToListAsync(ct);
        var summaries = await directory.SummariesAsync(projectId, ids, ct);
        IEnumerable<ObjectSummary> rows = summaries.Values;
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            rows = rows.Where(s => s.Title.Contains(term, StringComparison.OrdinalIgnoreCase) || (s.Subtitle?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                                   s.Id.ToString().StartsWith(term, StringComparison.OrdinalIgnoreCase));
        }
        return rows.OrderBy(s => s.Type).ThenBy(s => s.Title).Take(limit).ToList();
    }

    public async Task<ObjectDetail> GetAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        var role = await access.ReadAsync(projectId, ct);
        var summaries = await directory.SummariesAsync(projectId, [id], ct);
        if (!summaries.TryGetValue(id, out var summary)) throw new NotFoundException("Object", id);
        object? entity = summary.Type switch
        {
            "Idea" => await db.Ideas.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "StoryEvent" => await db.StoryEvents.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "Scene" => await db.Scenes.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "Character" => await db.Characters.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "Sequence" => await db.Sequences.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "NarrativeVersion" => await db.NarrativeVersions.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "NarrativeItem" => await db.NarrativeItems.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "ScreenplayRevision" => await db.ScreenplayRevisions.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "Shot" => await db.Shots.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "Requirement" => await db.Requirements.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "Take" => await db.Takes.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            "MediaAsset" => await db.MediaAssets.AsNoTracking().FirstAsync(x => x.Id == id, ct),
            // Contact, address and rate are restricted to editors and above (spec §25 field-level access).
            "Resource" => access.CanViewRestrictedFields(role)
                ? await db.Resources.AsNoTracking().FirstAsync(x => x.Id == id, ct)
                : await db.Resources.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new { x.Id, Category = x.Category.ToString(), x.Name, x.Department, x.Role, x.CharacterId, x.Unit, Status = x.Status.ToString(), x.Notes, x.Version, x.CreatedAt, x.UpdatedAt })
                    .FirstAsync(ct),
            _ => null,
        };
        var fields = JsonSerializer.SerializeToElement(entity, entity?.GetType() ?? typeof(object), Json);

        var rels = await db.Relations.AsNoTracking().Where(r => r.ProjectId == projectId && (r.SourceId == id || r.TargetId == id)).OrderBy(r => r.Type).ToListAsync(ct);
        var otherIds = rels.Select(r => r.SourceId == id ? r.TargetId : r.SourceId).ToList();
        var others = await directory.SummariesAsync(projectId, otherIds, ct);
        var links = new List<LinkView>();
        foreach (var r in rels)
        {
            var outgoing = r.SourceId == id;
            var otherId = outgoing ? r.TargetId : r.SourceId;
            if (!others.TryGetValue(otherId, out var other)) continue; // hidden (e.g. someone else's private idea)
            var def = RelationTypes.All.GetValueOrDefault(r.Type);
            links.Add(new LinkView(r.Id, r.Type, outgoing ? "outgoing" : "incoming",
                outgoing ? r.Type.ToLowerInvariant().Replace('_', ' ') : def?.InverseLabel ?? r.Type.ToLowerInvariant(),
                other, r.Strength.ToString(), r.Status.ToString(), r.Origin.ToString()));
        }
        var provenanceCount = await db.Provenance.CountAsync(p => p.ObjectId == id, ct);
        var audit = await AuditAsync(projectId, id, 25, ct);
        return new ObjectDetail(summary, fields, links, provenanceCount, audit);
    }

    /// <summary>Bounded neighbourhood traversal (spec §38 relationship explorer).</summary>
    public async Task<GraphDto> GraphAsync(Guid projectId, Guid root, int depth, int maxNodes, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        depth = Math.Clamp(depth, 1, 3);
        maxNodes = Math.Clamp(maxNodes, 10, 500);
        var rootSummary = (await directory.SummariesAsync(projectId, [root], ct)).GetValueOrDefault(root) ?? throw new NotFoundException("Object", root);
        var depthOf = new Dictionary<Guid, int> { [root] = 0 };
        var edges = new Dictionary<Guid, GraphEdge>();
        var frontier = new List<Guid> { root };
        var truncated = false;
        for (var d = 1; d <= depth && frontier.Count > 0 && !truncated; d++)
        {
            var ids = frontier;
            var rels = await db.Relations.AsNoTracking()
                .Where(r => r.ProjectId == projectId && r.Status != RelationStatus.Rejected && r.Status != RelationStatus.Retired &&
                            (ids.Contains(r.SourceId) || ids.Contains(r.TargetId)))
                .ToListAsync(ct);
            var next = new List<Guid>();
            foreach (var r in rels)
            {
                edges.TryAdd(r.Id, new GraphEdge(r.Id, r.Type, r.SourceId, r.TargetId, r.Strength.ToString(), r.Status.ToString()));
                foreach (var n in new[] { r.SourceId, r.TargetId })
                {
                    if (depthOf.ContainsKey(n)) continue;
                    if (depthOf.Count >= maxNodes) { truncated = true; break; }
                    depthOf[n] = d;
                    next.Add(n);
                }
            }
            frontier = next;
        }
        var summaries = await directory.SummariesAsync(projectId, depthOf.Keys.ToList(), ct);
        summaries[root] = rootSummary;
        var nodes = depthOf.Where(kv => summaries.ContainsKey(kv.Key))
            .Select(kv => new GraphNode(kv.Key, summaries[kv.Key].Type, summaries[kv.Key].Title, summaries[kv.Key].Status, kv.Value)).ToList();
        var visible = nodes.Select(n => n.Id).ToHashSet();
        return new GraphDto(root, nodes, edges.Values.Where(e => visible.Contains(e.Source) && visible.Contains(e.Target)).ToList(), truncated);
    }

    public async Task<IReadOnlyList<AuditView>> AuditAsync(Guid projectId, Guid? objectId, int limit, CancellationToken ct,
        string? action = null, string? objectType = null, Guid? actorId = null)
    {
        await access.ReadAsync(projectId, ct);
        var hidden = await HiddenPrivateIdsAsync(projectId, ct);
        if (objectId is { } targetId && hidden.Contains(targetId)) return [];

        var q = db.AuditLog.AsNoTracking().Where(a => a.ProjectId == projectId);
        if (objectId is { } oid) q = q.Where(a => a.ObjectId == oid);
        if (!string.IsNullOrWhiteSpace(action))
        {
            var term = action.Trim();
            q = q.Where(a => a.Action.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(objectType)) q = q.Where(a => a.ObjectType == objectType.Trim());
        if (actorId is { } aid) q = q.Where(a => a.ActorId == aid);
        if (hidden.Count > 0) q = q.Where(a => a.ObjectId == null || !hidden.Contains(a.ObjectId.Value));

        var rows = await (from a in q
                          join u in db.Users.AsNoTracking() on a.ActorId equals u.Id into uj
                          from u in uj.DefaultIfEmpty()
                          orderby a.At descending, a.Id descending
                          select new { a, Name = (string?)u.DisplayName }).Take(Math.Clamp(limit, 1, 500)).ToListAsync(ct);
        return rows.Select(r => new AuditView(r.a.Id, r.a.Action, r.a.ActorId, r.Name, r.a.ObjectId, r.a.ObjectType,
            r.a.Changes?.RootElement.Clone(), r.a.CorrelationId, r.a.At)).ToList();
    }

    public async Task<IReadOnlyList<ConnectionDto>> ConnectionsAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var conns = await db.Connections.AsNoTracking().Where(c => c.ProjectId == projectId).OrderBy(c => c.CreatedAt).ToListAsync(ct);
        var ids = conns.Select(c => c.Id).ToList();
        var runs = await db.ImportRuns.AsNoTracking().Where(r => r.ProjectId == projectId && ids.Contains(r.ConnectionId))
            .Select(r => new { r.ConnectionId, r.Status, r.StartedAt }).ToListAsync(ct);
        var bindings = await db.ExternalBindings.AsNoTracking().Where(b => b.ProjectId == projectId && ids.Contains(b.ConnectionId) && b.Status == BindingStatus.Active)
            .GroupBy(b => b.ConnectionId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
        return conns.Select(c =>
        {
            var myRuns = runs.Where(r => r.ConnectionId == c.Id).OrderByDescending(r => r.StartedAt).ToList();
            var last = myRuns.FirstOrDefault();
            return new ConnectionDto(c.Id, c.ConnectorType, c.ConnectorVersion, c.Name, c.Enabled ? "Enabled" : "Disabled",
                myRuns.Count, last?.StartedAt, last?.Status.ToString(), bindings.GetValueOrDefault(c.Id), c.CreatedAt);
        }).ToList();
    }

    public async Task<OverviewDto> OverviewAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var user = ctx.RequireUser();
        var counts = await db.OntologyObjects.AsNoTracking().Where(o => o.ProjectId == projectId && !o.Retired)
            .GroupBy(o => o.ObjectType).Select(g => new { g.Key, C = g.Count() }).ToListAsync(ct);
        var privateIdeas = await db.Ideas.CountAsync(i => i.ProjectId == projectId && i.Visibility == Visibility.Private && i.AuthorId != user, ct);
        var privateVersions = await db.NarrativeVersions.CountAsync(v => v.ProjectId == projectId && v.Visibility == Visibility.Private && v.AuthorId != user, ct);
        var privateItems = await (from i in db.NarrativeItems.AsNoTracking()
                                  join v in db.NarrativeVersions.AsNoTracking() on i.NarrativeVersionId equals v.Id
                                  where i.ProjectId == projectId && v.Visibility == Visibility.Private && v.AuthorId != user
                                  select i.Id).CountAsync(ct);
        var dict = counts.ToDictionary(c => c.Key.ToString(), c => c.Key switch
        {
            ObjectType.Idea => Math.Max(0, c.C - privateIdeas),
            ObjectType.NarrativeVersion => Math.Max(0, c.C - privateVersions),
            ObjectType.NarrativeItem => Math.Max(0, c.C - privateItems),
            _ => c.C,
        });
        var relCount = await db.Relations.CountAsync(r => r.ProjectId == projectId && r.Status == RelationStatus.Asserted, ct);
        var unplaced = await db.Ideas.CountAsync(i => i.ProjectId == projectId && i.Status == IdeaStatus.Inbox &&
            (i.Visibility == Visibility.Project || i.AuthorId == user) && !db.NarrativeItems.Any(n => n.IdeaId == i.Id), ct);
        var open = await db.ReconciliationCases.CountAsync(c => c.ProjectId == projectId && c.Status == ReconciliationStatus.Open, ct);
        var last = await (from r in db.ImportRuns.AsNoTracking()
                          where r.ProjectId == projectId
                          join a in db.SourceArtifacts on r.SourceArtifactId equals a.Id into aj
                          from a in aj.DefaultIfEmpty()
                          orderby r.StartedAt descending
                          select new ImportRunSummary(r.Id, r.Status.ToString(), r.StartedAt, a.FileName)).FirstOrDefaultAsync(ct);
        var freshness = new List<string>();
        if (last is null) freshness.Add("No external sources connected; every object is natively authored.");
        else freshness.Add($"Last import: {last.Status} at {last.StartedAt:u}.");
        if (open > 0) freshness.Add($"{open} identity decision(s) await review; affected scenes are provisional.");
        return new OverviewDto(projectId, dict, relCount, unplaced, open,
            dict.GetValueOrDefault(nameof(ObjectType.NarrativeVersion)), dict.GetValueOrDefault(nameof(ObjectType.ScreenplayRevision)), last, freshness);
    }

    private async Task<HashSet<Guid>> HiddenPrivateIdsAsync(Guid projectId, CancellationToken ct)
    {
        var user = ctx.RequireUser();
        var hiddenIdeas = await db.Ideas.AsNoTracking()
            .Where(i => i.ProjectId == projectId && i.Visibility == Visibility.Private && i.AuthorId != user)
            .Select(i => i.Id).ToListAsync(ct);
        var hiddenVersions = await db.NarrativeVersions.AsNoTracking()
            .Where(v => v.ProjectId == projectId && v.Visibility == Visibility.Private && v.AuthorId != user)
            .Select(v => v.Id).ToListAsync(ct);
        var hiddenItems = hiddenVersions.Count == 0
            ? []
            : await db.NarrativeItems.AsNoTracking()
                .Where(i => i.ProjectId == projectId && hiddenVersions.Contains(i.NarrativeVersionId))
                .Select(i => i.Id).ToListAsync(ct);
        var set = new HashSet<Guid>(hiddenIdeas);
        set.UnionWith(hiddenVersions);
        set.UnionWith(hiddenItems);
        return set;
    }
}
