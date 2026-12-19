using FilmOS.Application.Common;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Ordering;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Narrative;

public sealed record NarrativeVersionDto(Guid Id, string Label, string? Description, Guid? ParentId, string State, string Visibility,
    Guid AuthorId, int ItemCount, long Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record NarrativeItemDto(Guid Id, string OrderKey, int Position, Guid? SceneId, Guid? EventId, Guid? IdeaId,
    string? Label, string DisplayTitle, string Kind, Guid? SequenceId, string? Note, int? EstimatedDurationSeconds,
    string? SceneHeading, string? SceneStatus, long Version);

public sealed record NarrativeVersionDetailDto(NarrativeVersionDto Version, IReadOnlyList<NarrativeItemDto> Items, int? EstimatedRuntimeSeconds, int ItemsWithoutDuration);

public sealed record CreateNarrativeVersionRequest(string Label, string? Description, Visibility? Visibility);

public sealed record BranchRequest(string Label, string? Description, Visibility? Visibility);

public sealed record UpdateNarrativeVersionRequest(string? Label, string? Description, NarrativeVersionState? State, Visibility? Visibility, long? ExpectedVersion);

public sealed record AddItemRequest(Guid? SceneId, Guid? EventId, Guid? IdeaId, string? Label, Guid? AfterItemId, bool AtStart,
    Guid? SequenceId, string? Note, int? EstimatedDurationSeconds, long? ExpectedVersion, string? IdempotencyKey);

public sealed record ReorderRequest(Guid ItemId, Guid? AfterItemId, long? ExpectedVersion, string? IdempotencyKey);

public sealed record ReorderResult(Guid VersionId, long Version, Guid ItemId, string OrderKey, int Position, Guid ChangeId);

public sealed record UpdateItemRequest(string? Label, string? Note, int? EstimatedDurationSeconds, Guid? SequenceId, bool ClearSequence, long? ExpectedVersion);

public sealed record CompareEntry(string Key, string Title, int? PositionA, int? PositionB, string Change);

public sealed record CompareResult(Guid VersionA, Guid VersionB, IReadOnlyList<CompareEntry> Entries, int? RuntimeA, int? RuntimeB);

/// <summary>Audience-order operations. Never touches fictional chronology or schedules (FR-04).</summary>
public sealed class NarrativeService(OntologyWriter w, ProjectAccess access, RequestContext ctx, Idempotency idempotency)
{
    private FilmOsDbContext Db => w.Db;

    private IQueryable<NarrativeVersion> VisibleVersions(Guid projectId)
    {
        var user = ctx.RequireUser();
        return Db.NarrativeVersions.Where(v => v.ProjectId == projectId && (v.Visibility == Visibility.Project || v.AuthorId == user));
    }

    public async Task<IReadOnlyList<NarrativeVersionDto>> ListVersionsAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var versions = await VisibleVersions(projectId).AsNoTracking().OrderBy(v => v.CreatedAt).ToListAsync(ct);
        var ids = versions.Select(v => v.Id).ToList();
        var counts = await Db.NarrativeItems.AsNoTracking().Where(i => ids.Contains(i.NarrativeVersionId))
            .GroupBy(i => i.NarrativeVersionId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
        return versions.Select(v => ToDto(v, counts.GetValueOrDefault(v.Id))).ToList();
    }

    public async Task<NarrativeVersionDto> CreateVersionAsync(Guid projectId, CreateNarrativeVersionRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var v = w.Register(new NarrativeVersion
        {
            ProjectId = projectId,
            Label = Guard.Required(req.Label, "label", 200),
            Description = req.Description,
            AuthorId = ctx.RequireUser(),
            Visibility = req.Visibility ?? Visibility.Project,
        });
        w.Audit(projectId, "narrative_version.created", v.Id, ObjectType.NarrativeVersion);
        await w.SaveAsync(ct);
        return ToDto(v, 0);
    }

    /// <summary>Copy-on-write branch: placements are copied with the same keys; the source is untouched (FR-05).</summary>
    public async Task<NarrativeVersionDto> BranchAsync(Guid projectId, Guid versionId, BranchRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var source = await VisibleVersions(projectId).AsNoTracking().FirstOrDefaultAsync(v => v.Id == versionId, ct) ?? throw new NotFoundException("Narrative version", versionId);
        var branch = w.Register(new NarrativeVersion
        {
            ProjectId = projectId,
            Label = Guard.Required(req.Label, "label", 200),
            Description = req.Description,
            ParentId = source.Id,
            AuthorId = ctx.RequireUser(),
            Visibility = req.Visibility ?? source.Visibility,
        });
        var items = await Db.NarrativeItems.AsNoTracking().Where(i => i.NarrativeVersionId == versionId).ToListAsync(ct);
        foreach (var i in items)
        {
            w.Register(new NarrativeItem
            {
                ProjectId = projectId,
                NarrativeVersionId = branch.Id,
                OrderKey = i.OrderKey,
                SceneId = i.SceneId,
                EventId = i.EventId,
                IdeaId = i.IdeaId,
                Label = i.Label,
                SequenceId = i.SequenceId,
                Note = i.Note,
                EstimatedDurationSeconds = i.EstimatedDurationSeconds,
            });
        }
        w.Audit(projectId, "narrative_version.branched", branch.Id, ObjectType.NarrativeVersion, new { parentId = source.Id, items = items.Count });
        w.Emit("NarrativeVersionBranched", projectId, branch.Id, branch.Version, new { parentId = source.Id });
        await w.SaveAsync(ct);
        return ToDto(branch, items.Count);
    }

    public async Task<NarrativeVersionDto> UpdateVersionAsync(Guid projectId, Guid versionId, UpdateNarrativeVersionRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var v = await VisibleVersions(projectId).FirstOrDefaultAsync(x => x.Id == versionId, ct) ?? throw new NotFoundException("Narrative version", versionId);
        Guard.ExpectVersion("Narrative version", req.ExpectedVersion, v.Version);
        if (req.Label is not null) v.Label = Guard.Required(req.Label, "label", 200);
        if (req.Description is not null) v.Description = req.Description;
        if (req.Visibility is { } vis)
        {
            if (v.AuthorId != ctx.RequireUser()) throw new ForbiddenException("Only the author can change a version's visibility.");
            v.Visibility = vis;
        }
        if (req.State is { } st)
        {
            if (v.State == NarrativeVersionState.Locked && st == NarrativeVersionState.Draft)
                throw new DomainValidationException("version_locked", "Locked versions are immutable. Branch it to continue editing.");
            v.State = st;
        }
        w.Audit(projectId, "narrative_version.updated", versionId, ObjectType.NarrativeVersion, req);
        await w.SaveAsync(ct);
        var count = await Db.NarrativeItems.CountAsync(i => i.NarrativeVersionId == versionId, ct);
        return ToDto(v, count);
    }

    public async Task<NarrativeVersionDetailDto> GetVersionAsync(Guid projectId, Guid versionId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var v = await VisibleVersions(projectId).AsNoTracking().FirstOrDefaultAsync(x => x.Id == versionId, ct) ?? throw new NotFoundException("Narrative version", versionId);
        var items = await LoadItemsAsync(projectId, versionId, ct);
        var durations = items.Select(i => i.EstimatedDurationSeconds).ToList();
        var known = durations.Where(d => d is not null).Sum(d => d!.Value);
        var unknown = durations.Count(d => d is null);
        return new NarrativeVersionDetailDto(ToDto(v, items.Count), items, durations.Count == 0 ? null : known, unknown);
    }

    public Task<NarrativeItemDto> AddItemAsync(Guid projectId, Guid versionId, AddItemRequest req, CancellationToken ct) =>
        idempotency.RunAsync(projectId, req.IdempotencyKey, $"add-item:{versionId}", async () =>
        {
            await access.WriteAsync(projectId, ct);
            var v = await EditableVersionAsync(projectId, versionId, req.ExpectedVersion, ct);
            if (req.SceneId is null && req.EventId is null && req.IdeaId is null && string.IsNullOrWhiteSpace(req.Label))
                throw new DomainValidationException("empty_item", "A narrative item needs a scene, event, idea or label.");
            await EnsureRefsAsync(projectId, req.SceneId, req.EventId, req.IdeaId, req.SequenceId, ct);

            var keys = await Db.NarrativeItems.Where(i => i.NarrativeVersionId == versionId).OrderBy(i => i.OrderKey)
                .Select(i => new { i.Id, i.OrderKey }).ToListAsync(ct);
            string key;
            if (req.AtStart) key = OrderKeys.Between(null, keys.FirstOrDefault()?.OrderKey);
            else if (req.AfterItemId is { } after)
            {
                var idx = keys.FindIndex(k => k.Id == after);
                if (idx < 0) throw new NotFoundException("Narrative item", after);
                key = OrderKeys.Between(keys[idx].OrderKey, idx + 1 < keys.Count ? keys[idx + 1].OrderKey : null);
            }
            else key = OrderKeys.Between(keys.LastOrDefault()?.OrderKey, null);

            var item = w.Register(new NarrativeItem
            {
                ProjectId = projectId,
                NarrativeVersionId = versionId,
                OrderKey = key,
                SceneId = req.SceneId,
                EventId = req.EventId,
                IdeaId = req.IdeaId,
                Label = req.Label?.Trim(),
                SequenceId = req.SequenceId,
                Note = req.Note,
                EstimatedDurationSeconds = req.EstimatedDurationSeconds is < 0 ? throw new DomainValidationException("negative_duration", "Duration must be non-negative.") : req.EstimatedDurationSeconds,
            });
            Touch(v);
            w.Audit(projectId, "narrative_item.added", item.Id, ObjectType.NarrativeItem, new { versionId, key });
            w.Emit("NarrativeOrderChanged", projectId, versionId, v.Version + 1, new { itemId = item.Id, change = "added" });
            await w.SaveAsync(ct);
            return (await LoadItemsAsync(projectId, versionId, ct)).First(i => i.Id == item.Id);
        }, ct);

    /// <summary>ReorderNarrative action (spec §18): updates occurrence keys only.</summary>
    public Task<ReorderResult> ReorderAsync(Guid projectId, Guid versionId, ReorderRequest req, CancellationToken ct) =>
        idempotency.RunAsync(projectId, req.IdempotencyKey, $"reorder:{versionId}", async () =>
        {
            await access.WriteAsync(projectId, ct);
            var v = await EditableVersionAsync(projectId, versionId, req.ExpectedVersion, ct);
            var items = await Db.NarrativeItems.Where(i => i.NarrativeVersionId == versionId).OrderBy(i => i.OrderKey).ToListAsync(ct);
            var moving = items.FirstOrDefault(i => i.Id == req.ItemId) ?? throw new NotFoundException("Narrative item", req.ItemId);
            if (req.AfterItemId == req.ItemId) throw new DomainValidationException("invalid_reorder", "An item cannot be placed after itself.");
            var others = items.Where(i => i.Id != req.ItemId).ToList();
            string key;
            int position;
            if (req.AfterItemId is null)
            {
                key = OrderKeys.Between(null, others.FirstOrDefault()?.OrderKey);
                position = 0;
            }
            else
            {
                var idx = others.FindIndex(i => i.Id == req.AfterItemId);
                if (idx < 0) throw new NotFoundException("Narrative item", req.AfterItemId);
                key = OrderKeys.Between(others[idx].OrderKey, idx + 1 < others.Count ? others[idx + 1].OrderKey : null);
                position = idx + 1;
            }
            moving.OrderKey = key;
            Touch(v);
            var changeId = Ids.New();
            w.Audit(projectId, "narrative.reordered", versionId, ObjectType.NarrativeVersion, new { changeId, req.ItemId, req.AfterItemId, key });
            w.Emit("NarrativeOrderChanged", projectId, versionId, v.Version + 1, new { changeId, itemId = req.ItemId, change = "moved" });
            await w.SaveAsync(ct);
            return new ReorderResult(versionId, v.Version, moving.Id, key, position, changeId);
        }, ct);

    public async Task<NarrativeItemDto> UpdateItemAsync(Guid projectId, Guid versionId, Guid itemId, UpdateItemRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var v = await EditableVersionAsync(projectId, versionId, null, ct);
        var item = await Db.NarrativeItems.FirstOrDefaultAsync(i => i.NarrativeVersionId == versionId && i.Id == itemId, ct) ?? throw new NotFoundException("Narrative item", itemId);
        Guard.ExpectVersion("Narrative item", req.ExpectedVersion, item.Version);
        if (req.Label is not null) item.Label = req.Label.Trim().Length == 0 ? null : req.Label.Trim();
        if (req.Note is not null) item.Note = req.Note;
        if (req.EstimatedDurationSeconds is { } d)
            item.EstimatedDurationSeconds = d < 0 ? throw new DomainValidationException("negative_duration", "Duration must be non-negative.") : d;
        if (req.ClearSequence) item.SequenceId = null;
        else if (req.SequenceId is { } seq) { await EnsureRefsAsync(projectId, null, null, null, seq, ct); item.SequenceId = seq; }
        Touch(v);
        w.Audit(projectId, "narrative_item.updated", itemId, ObjectType.NarrativeItem, req);
        await w.SaveAsync(ct);
        return (await LoadItemsAsync(projectId, versionId, ct)).First(i => i.Id == itemId);
    }

    /// <summary>Removes a placement. The underlying scene, event or idea is untouched.</summary>
    public async Task RemoveItemAsync(Guid projectId, Guid versionId, Guid itemId, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var v = await EditableVersionAsync(projectId, versionId, null, ct);
        var item = await Db.NarrativeItems.FirstOrDefaultAsync(i => i.NarrativeVersionId == versionId && i.Id == itemId, ct) ?? throw new NotFoundException("Narrative item", itemId);
        var hasRelations = await Db.Relations.AnyAsync(r => r.SourceId == itemId || r.TargetId == itemId, ct);
        if (hasRelations)
            throw new DomainValidationException("item_has_relations", "This occurrence has relations (e.g. REVEALS). Retire them first.");
        Db.NarrativeItems.Remove(item);
        var reg = await Db.OntologyObjects.FirstAsync(o => o.ProjectId == projectId && o.Id == itemId, ct);
        Db.OntologyObjects.Remove(reg);
        Touch(v);
        w.Audit(projectId, "narrative_item.removed", itemId, ObjectType.NarrativeItem, new { versionId });
        w.Emit("NarrativeOrderChanged", projectId, versionId, v.Version + 1, new { itemId, change = "removed" });
        await w.SaveAsync(ct);
    }

    /// <summary>Evenly respaces keys when they grow long (spec §17 periodic rebalancing).</summary>
    public async Task<NarrativeVersionDetailDto> RebalanceAsync(Guid projectId, Guid versionId, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await using var tx = Db.Database.CurrentTransaction is null ? await Db.Database.BeginTransactionAsync(ct) : null;
        var v = await EditableVersionAsync(projectId, versionId, null, ct);
        var items = await Db.NarrativeItems.Where(i => i.NarrativeVersionId == versionId).OrderBy(i => i.OrderKey).ToListAsync(ct);
        var keys = OrderKeys.EvenlySpaced(items.Count);
        // Two phases inside one transaction avoid transient unique violations on (version, order_key) without risking partial ~tmp state.
        for (var i = 0; i < items.Count; i++) items[i].OrderKey = "~tmp" + i.ToString("D6");
        await w.SaveAsync(ct);
        for (var i = 0; i < items.Count; i++) items[i].OrderKey = keys[i];
        Touch(v);
        w.Audit(projectId, "narrative.rebalanced", versionId, ObjectType.NarrativeVersion, new { items = items.Count });
        await w.SaveAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return await GetVersionAsync(projectId, versionId, ct);
    }

    /// <summary>Compares two presentations by the identity of what they place (spec §5 Compare mode).</summary>
    public async Task<CompareResult> CompareAsync(Guid projectId, Guid a, Guid b, CancellationToken ct)
    {
        var va = await GetVersionAsync(projectId, a, ct);
        var vb = await GetVersionAsync(projectId, b, ct);
        static string KeyOf(NarrativeItemDto i, int occurrence) =>
            (i.SceneId?.ToString() ?? i.EventId?.ToString() ?? i.IdeaId?.ToString() ?? "label:" + i.Label) + "#" + occurrence;
        static Dictionary<string, (int Pos, NarrativeItemDto Item)> Index(IReadOnlyList<NarrativeItemDto> items)
        {
            var seen = new Dictionary<string, int>();
            var result = new Dictionary<string, (int, NarrativeItemDto)>();
            for (var p = 0; p < items.Count; p++)
            {
                var baseKey = KeyOf(items[p], 0);
                var n = seen.GetValueOrDefault(baseKey);
                seen[baseKey] = n + 1;
                result[KeyOf(items[p], n)] = (p, items[p]);
            }
            return result;
        }
        var ia = Index(va.Items);
        var ib = Index(vb.Items);
        var entries = new List<CompareEntry>();
        foreach (var (key, (pos, item)) in ia.OrderBy(x => x.Value.Pos))
        {
            if (ib.TryGetValue(key, out var other))
                entries.Add(new CompareEntry(key, item.DisplayTitle, pos, other.Pos, pos == other.Pos ? "same" : "moved"));
            else
                entries.Add(new CompareEntry(key, item.DisplayTitle, pos, null, "only_in_a"));
        }
        foreach (var (key, (pos, item)) in ib.OrderBy(x => x.Value.Pos))
            if (!ia.ContainsKey(key)) entries.Add(new CompareEntry(key, item.DisplayTitle, null, pos, "only_in_b"));
        return new CompareResult(a, b, entries, va.EstimatedRuntimeSeconds, vb.EstimatedRuntimeSeconds);
    }

    internal async Task<List<NarrativeItemDto>> LoadItemsAsync(Guid projectId, Guid versionId, CancellationToken ct)
    {
        var user = ctx.RequireUser();
        var rows = await (from i in Db.NarrativeItems.AsNoTracking()
                          where i.NarrativeVersionId == versionId && i.ProjectId == projectId
                          join s in Db.Scenes on i.SceneId equals s.Id into sj
                          from s in sj.DefaultIfEmpty()
                          join e in Db.StoryEvents on i.EventId equals e.Id into ej
                          from e in ej.DefaultIfEmpty()
                          join d in Db.Ideas on i.IdeaId equals d.Id into dj
                          from d in dj.DefaultIfEmpty()
                          orderby i.OrderKey
                          select new { i, s, e, d }).ToListAsync(ct);
        var result = new List<NarrativeItemDto>(rows.Count);
        var pos = 0;
        foreach (var r in rows)
        {
            // Placements of someone else's private idea are not visible.
            if (r.d is not null && r.d.Visibility == Visibility.Private && r.d.AuthorId != user) continue;
            var (title, kind) = r.s is not null ? (r.s.Title, "scene")
                : r.e is not null ? (r.e.Title, "event")
                : r.d is not null ? (r.d.Title, "idea")
                : (r.i.Label ?? "Untitled", "provisional");
            if (r.i.Label is not null && kind != "provisional") title = $"{title} — {r.i.Label}";
            result.Add(new NarrativeItemDto(r.i.Id, r.i.OrderKey, pos++, r.i.SceneId, r.i.EventId, r.i.IdeaId, r.i.Label, title, kind,
                r.i.SequenceId, r.i.Note, r.i.EstimatedDurationSeconds ?? r.s?.EstimatedDurationSeconds, r.s?.Heading, r.s?.Status.ToString(), r.i.Version));
        }
        return result;
    }

    private async Task<NarrativeVersion> EditableVersionAsync(Guid projectId, Guid versionId, long? expected, CancellationToken ct)
    {
        var v = await VisibleVersions(projectId).FirstOrDefaultAsync(x => x.Id == versionId, ct) ?? throw new NotFoundException("Narrative version", versionId);
        if (v.State != NarrativeVersionState.Draft)
            throw new DomainValidationException("version_not_draft", "Only draft narrative versions can be changed. Branch it to experiment.");
        Guard.ExpectVersion("Narrative version", expected, v.Version);
        return v;
    }

    private async Task EnsureRefsAsync(Guid projectId, Guid? scene, Guid? ev, Guid? idea, Guid? sequence, CancellationToken ct)
    {
        var user = ctx.RequireUser();
        if (scene is { } s && !await Db.Scenes.AnyAsync(x => x.ProjectId == projectId && x.Id == s && x.Status != SceneStatus.Retired, ct))
            throw new NotFoundException("Scene", s);
        if (ev is { } e && !await Db.StoryEvents.AnyAsync(x => x.ProjectId == projectId && x.Id == e, ct))
            throw new NotFoundException("Story event", e);
        if (idea is { } i && !await Db.Ideas.AnyAsync(x => x.ProjectId == projectId && x.Id == i && (x.Visibility == Visibility.Project || x.AuthorId == user), ct))
            throw new NotFoundException("Idea", i);
        if (sequence is { } q && !await Db.Sequences.AnyAsync(x => x.ProjectId == projectId && x.Id == q, ct))
            throw new NotFoundException("Sequence", q);
    }

    /// <summary>Bumps the version's concurrency token: any placement change is a change to the version.</summary>
    private static void Touch(NarrativeVersion v) => v.UpdatedAt = DateTimeOffset.UtcNow;

    private static NarrativeVersionDto ToDto(NarrativeVersion v, int count) =>
        new(v.Id, v.Label, v.Description, v.ParentId, v.State.ToString(), v.Visibility.ToString(), v.AuthorId, count, v.Version, v.CreatedAt, v.UpdatedAt);
}
