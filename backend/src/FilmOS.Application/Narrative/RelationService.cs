using FilmOS.Application.Common;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Model;
using FilmOS.Ontology.Relations;
using FilmOS.Ontology.Temporal;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Narrative;

public sealed record RelationDto(Guid Id, string Type, Guid SourceId, string SourceType, Guid TargetId, string TargetType,
    string Strength, string Status, string Origin, double? Confidence, string? Note, Guid? NarrativeVersionId, long Version, DateTimeOffset CreatedAt);

public sealed record CreateRelationRequest(string Type, Guid SourceId, Guid TargetId, RelationStrength? Strength, string? Note,
    Guid? NarrativeVersionId, RelationStatus? Status, double? Confidence);

public sealed record UpdateRelationRequest(RelationStrength? Strength, RelationStatus? Status, string? Note, long? ExpectedVersion);

public sealed record RelationTypeDto(string Name, string Description, IReadOnlyList<string> SourceTypes, IReadOnlyList<string> TargetTypes,
    bool Acyclic, string? InverseLabel);

public sealed record ChronologyDto(IReadOnlyList<StoryEventDto> Events, IReadOnlyList<Guid> PossibleOrder, IReadOnlyList<Guid> InCycle,
    IReadOnlyList<RelationDto> Precedes);

public sealed class RelationService(OntologyWriter w, ProjectAccess access, RequestContext ctx)
{
    private FilmOsDbContext Db => w.Db;

    public static RelationDto ToDto(Relation r) => new(r.Id, r.Type, r.SourceId, r.SourceType.ToString(), r.TargetId, r.TargetType.ToString(),
        r.Strength.ToString(), r.Status.ToString(), r.Origin.ToString(), r.Confidence, r.Note, r.NarrativeVersionId, r.Version, r.CreatedAt);

    public static IReadOnlyList<RelationTypeDto> Types() => RelationTypes.All.Values
        .Select(d => new RelationTypeDto(d.Name, d.Description, d.SourceTypes.Select(t => t.ToString()).ToList(),
            d.TargetTypes.Select(t => t.ToString()).ToList(), d.RequiresAcyclicStrictEdges, d.InverseLabel))
        .ToList();

    public async Task<RelationDto> CreateAsync(Guid projectId, CreateRelationRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var endpoints = await Db.OntologyObjects.AsNoTracking()
            .Where(o => o.ProjectId == projectId && (o.Id == req.SourceId || o.Id == req.TargetId))
            .ToDictionaryAsync(o => o.Id, ct);
        // Endpoints outside this project are reported as not found (no cross-project disclosure).
        if (!endpoints.TryGetValue(req.SourceId, out var source)) throw new NotFoundException("Source object", req.SourceId);
        if (!endpoints.TryGetValue(req.TargetId, out var target)) throw new NotFoundException("Target object", req.TargetId);
        if (source.Retired || target.Retired)
            throw new DomainValidationException("retired_endpoint", "Retired objects cannot receive new relations; restore them first.");
        await EnsurePrivateIdeaVisibleAsync(projectId, [req.SourceId, req.TargetId], ct);

        var def = RelationTypes.ValidateEndpoints(req.Type, source.ObjectType, target.ObjectType, req.SourceId == req.TargetId);
        var strength = req.Strength ?? RelationStrength.Strict;
        if (req.NarrativeVersionId is { } nv && !await Db.NarrativeVersions.AnyAsync(v => v.ProjectId == projectId && v.Id == nv, ct))
            throw new NotFoundException("Narrative version", nv);
        if (req.Confidence is < 0 or > 1) throw new DomainValidationException("invalid_confidence", "Confidence must be between 0 and 1.");

        var duplicate = await Db.Relations.AnyAsync(r => r.ProjectId == projectId && r.Type == def.Name && r.SourceId == req.SourceId &&
            r.TargetId == req.TargetId && r.NarrativeVersionId == req.NarrativeVersionId &&
            (r.Status == RelationStatus.Asserted || r.Status == RelationStatus.Proposed), ct);
        if (duplicate) throw new ConflictException("duplicate_relation", $"An active {def.Name} relation already links these objects.");

        if (def.RequiresAcyclicStrictEdges && strength == RelationStrength.Strict)
            await EnsureAcyclicAsync(projectId, def.Name, req.SourceId, req.TargetId, ct);

        var rel = Stage(projectId, def.Name, req.SourceId, source.ObjectType, req.TargetId, target.ObjectType, strength, Origin.User, req.Note);
        rel.NarrativeVersionId = req.NarrativeVersionId;
        rel.Status = req.Status ?? RelationStatus.Asserted;
        rel.Confidence = req.Confidence;
        w.Audit(projectId, "relation.created", rel.Id, null, new { rel.Type, rel.SourceId, rel.TargetId, strength = strength.ToString() });
        w.Emit("RelationAsserted", projectId, rel.Id, rel.Version, new { rel.Type, rel.SourceId, rel.TargetId });
        await w.SaveAsync(ct);
        return ToDto(rel);
    }

    /// <summary>Adds a relation to the unit of work without saving. The caller has already validated the endpoints.</summary>
    public Relation Stage(Guid projectId, string type, Guid sourceId, ObjectType sourceType, Guid targetId, ObjectType targetType,
        RelationStrength strength, Origin origin, string? note, RelationStatus status = RelationStatus.Asserted)
    {
        var rel = new Relation
        {
            Status = status,
            ProjectId = projectId,
            Type = type,
            SourceId = sourceId,
            SourceType = sourceType,
            TargetId = targetId,
            TargetType = targetType,
            Strength = strength,
            Origin = origin,
            Note = note,
            CreatedBy = ctx.UserId,
        };
        Db.Relations.Add(rel);
        return rel;
    }

    public async Task<IReadOnlyList<RelationDto>> ListAsync(Guid projectId, Guid? objectId, string? type, bool includeInactive, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Db.Relations.AsNoTracking().Where(r => r.ProjectId == projectId);
        if (objectId is { } oid) q = q.Where(r => r.SourceId == oid || r.TargetId == oid);
        if (!string.IsNullOrWhiteSpace(type)) { var t = type.Trim().ToUpperInvariant(); q = q.Where(r => r.Type == t); }
        if (!includeInactive) q = q.Where(r => r.Status == RelationStatus.Asserted || r.Status == RelationStatus.Proposed);
        var rows = await q.OrderBy(r => r.CreatedAt).Take(5000).ToListAsync(ct);
        var hidden = await HiddenPrivateIdeasAsync(projectId, ct);
        return rows.Where(r => !hidden.Contains(r.SourceId) && !hidden.Contains(r.TargetId)).Select(ToDto).ToList();
    }

    public async Task<RelationDto> UpdateAsync(Guid projectId, Guid id, UpdateRelationRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var rel = await Db.Relations.FirstOrDefaultAsync(r => r.ProjectId == projectId && r.Id == id, ct) ?? throw new NotFoundException("Relation", id);
        Guard.ExpectVersion("Relation", req.ExpectedVersion, rel.Version);
        var def = RelationTypes.Get(rel.Type);
        var becomesStrictActive =
            (req.Strength ?? rel.Strength) == RelationStrength.Strict &&
            (req.Status ?? rel.Status) is RelationStatus.Asserted &&
            !(rel.Strength == RelationStrength.Strict && rel.Status == RelationStatus.Asserted);
        if (def.RequiresAcyclicStrictEdges && becomesStrictActive)
            await EnsureAcyclicAsync(projectId, def.Name, rel.SourceId, rel.TargetId, ct, excludeRelationId: rel.Id);
        if (req.Strength is not null) rel.Strength = req.Strength.Value;
        if (req.Status is not null) rel.Status = req.Status.Value;
        if (req.Note is not null) rel.Note = Guard.Optional(req.Note, "note", 2000);
        w.Audit(projectId, "relation.updated", id, null, req);
        w.Emit("RelationChanged", projectId, id, rel.Version + 1, new { rel.Type, status = rel.Status.ToString() });
        await w.SaveAsync(ct);
        return ToDto(rel);
    }

    /// <summary>Relations are retired, not hard-deleted, so history survives.</summary>
    public async Task RetireAsync(Guid projectId, Guid id, long? expectedVersion, CancellationToken ct)
    {
        await UpdateAsync(projectId, id, new UpdateRelationRequest(null, RelationStatus.Retired, null, expectedVersion), ct);
    }

    public async Task<ChronologyDto> ChronologyAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var events = await Db.StoryEvents.AsNoTracking()
            .Where(e => e.ProjectId == projectId && e.Status != FilmOS.Narrative.LifecycleStatus.Retired)
            .OrderBy(e => e.ChronologyKey).ThenBy(e => e.CreatedAt).ToListAsync(ct);
        var precedes = await Db.Relations.AsNoTracking()
            .Where(r => r.ProjectId == projectId && r.Type == RelationTypes.Precedes && r.Status == RelationStatus.Asserted)
            .ToListAsync(ct);
        var rank = events.Select((e, i) => (e.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var strict = precedes.Where(r => r.Strength == RelationStrength.Strict).Select(r => (r.SourceId, r.TargetId));
        var (order, cycle) = TemporalGraph.TopologicalOrder(events.Select(e => e.Id), strict,
            Comparer<Guid>.Create((a, b) => rank.GetValueOrDefault(a).CompareTo(rank.GetValueOrDefault(b))));
        return new ChronologyDto(events.Select(e => e.ToDto()).ToList(), order, cycle, precedes.Select(ToDto).ToList());
    }

    private async Task EnsureAcyclicAsync(Guid projectId, string type, Guid source, Guid target, CancellationToken ct, Guid? excludeRelationId = null)
    {
        var edges = await Db.Relations.AsNoTracking()
            .Where(r => r.ProjectId == projectId && r.Type == type && r.Strength == RelationStrength.Strict &&
                        r.Status == RelationStatus.Asserted && r.Id != excludeRelationId)
            .Select(r => new { r.SourceId, r.TargetId }).ToListAsync(ct);
        var adj = TemporalGraph.BuildAdjacency(edges.Select(e => (e.SourceId, e.TargetId)));
        var path = TemporalGraph.FindPath(target, source, adj);
        if (path is not null)
            throw new DomainValidationException("relation_cycle",
                    $"Adding this strict {type} edge would create a cycle. Use a non-strict or ambiguous relation if the contradiction is deliberate.")
                .With("cyclePath", path.Append(target).ToArray())
                .With("suggestedStrength", nameof(RelationStrength.NonStrict));
    }

    private async Task EnsurePrivateIdeaVisibleAsync(Guid projectId, Guid[] ids, CancellationToken ct)
    {
        var hidden = await HiddenPrivateIdeasAsync(projectId, ct);
        foreach (var id in ids)
            if (hidden.Contains(id)) throw new NotFoundException("Object", id);
    }

    internal async Task<HashSet<Guid>> HiddenPrivateIdeasAsync(Guid projectId, CancellationToken ct)
    {
        var user = ctx.RequireUser();
        return (await Db.Ideas.AsNoTracking()
            .Where(i => i.ProjectId == projectId && i.Visibility == Visibility.Private && i.AuthorId != user)
            .Select(i => i.Id).ToListAsync(ct)).ToHashSet();
    }
}
