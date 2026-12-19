using System.Text.Json;
using FilmOS.Application.Common;
using FilmOS.Application.Narrative;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Integrations.Model;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Integrations;

public sealed record ReconciliationCaseDto(Guid Id, Guid ImportRunId, int SourceOrdinal, string SourceLabel, string Reason,
    JsonElement Candidates, JsonElement Incoming, Guid? ProvisionalSceneId, string Status, string? Resolution, Guid? ResolvedSceneId,
    Guid? ResolvedBy, DateTimeOffset? ResolvedAt, long Version, DateTimeOffset CreatedAt);

public sealed record ResolveCaseRequest(ReconciliationResolution Resolution, Guid? SceneId, long? ExpectedVersion);

public sealed record ProvenanceDto(Guid Id, Guid ImportRunId, string? FileName, string? ArtifactSha256, string? SourceRevision,
    string ParserVersion, string MappingVersion, string MatchMethod, IReadOnlyList<string> FieldPaths, JsonElement Evidence, DateTimeOffset RecordedAt);

public sealed record ObjectProvenanceDto(Guid ObjectId, string Origin, IReadOnlyList<ProvenanceDto> Records);

public sealed class ReconciliationService(OntologyWriter w, ProjectAccess access, RequestContext ctx, RelationService relations)
{
    private FilmOsDbContext Db => w.Db;

    public async Task<IReadOnlyList<ReconciliationCaseDto>> ListAsync(Guid projectId, ReconciliationStatus? status, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Db.ReconciliationCases.AsNoTracking().Where(c => c.ProjectId == projectId);
        if (status is { } s) q = q.Where(c => c.Status == s);
        return (await q.OrderBy(c => c.CreatedAt).ThenBy(c => c.SourceOrdinal).ToListAsync(ct)).Select(ToDto).ToList();
    }

    /// <summary>A human confirms, links, creates or rejects an uncertain identity (spec §36 step 5).</summary>
    public async Task<ReconciliationCaseDto> ResolveAsync(Guid projectId, Guid caseId, ResolveCaseRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await using var tx = await Db.Database.BeginTransactionAsync(ct);
        var rc = await Db.ReconciliationCases.FirstOrDefaultAsync(c => c.ProjectId == projectId && c.Id == caseId, ct) ?? throw new NotFoundException("Reconciliation case", caseId);
        Guard.ExpectVersion("Reconciliation case", req.ExpectedVersion, rc.Version);
        if (rc.Status != ReconciliationStatus.Open) throw new ConflictException("case_closed", "This case has already been resolved.");
        var provisional = rc.ProvisionalSceneId is { } pid ? await Db.Scenes.FirstOrDefaultAsync(s => s.Id == pid && s.ProjectId == projectId, ct) : null;

        switch (req.Resolution)
        {
            case ReconciliationResolution.LinkExisting:
            {
                var targetId = req.SceneId ?? throw new DomainValidationException("scene_required", "Choose the existing scene to link.");
                var target = await Db.Scenes.FirstOrDefaultAsync(s => s.ProjectId == projectId && s.Id == targetId, ct) ?? throw new NotFoundException("Scene", targetId);
                if (provisional is null) throw new DomainValidationException("no_provisional_scene", "This case has no provisional scene to merge.");
                if (target.Id == provisional.Id) throw new DomainValidationException("invalid_target", "Choose a different scene.");
                await MergeAsync(projectId, provisional, target, rc, ct);
                rc.ResolvedSceneId = target.Id;
                break;
            }
            case ReconciliationResolution.CreateNew:
                if (provisional is null) throw new DomainValidationException("no_provisional_scene", "This case has no provisional scene.");
                provisional.Status = SceneStatus.Draft;
                rc.ResolvedSceneId = provisional.Id;
                break;
            case ReconciliationResolution.Reject:
                if (provisional is not null)
                {
                    provisional.Status = SceneStatus.Retired;
                    await w.SetRetiredAsync(projectId, provisional.Id, true, ct);
                    var draftItems = await (from i in Db.NarrativeItems
                                            join v in Db.NarrativeVersions on i.NarrativeVersionId equals v.Id
                                            where i.SceneId == provisional.Id && v.State == NarrativeVersionState.Draft
                                            select i).ToListAsync(ct);
                    foreach (var i in draftItems)
                    {
                        Db.NarrativeItems.Remove(i);
                        Db.OntologyObjects.Remove(await Db.OntologyObjects.FirstAsync(o => o.ProjectId == projectId && o.Id == i.Id, ct));
                    }
                }
                break;
        }

        rc.Status = ReconciliationStatus.Resolved;
        rc.Resolution = req.Resolution;
        rc.ResolvedBy = ctx.UserId;
        rc.ResolvedAt = w.Now;
        w.Audit(projectId, "reconciliation.resolved", caseId, null, new { resolution = req.Resolution.ToString(), req.SceneId, provisional = provisional?.Id });
        w.Emit("ReconciliationCaseResolved", projectId, caseId, rc.Version + 1, new { resolution = req.Resolution.ToString(), sceneId = rc.ResolvedSceneId });
        await w.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(rc);
    }

    /// <summary>Moves the imported content and links from the provisional scene onto the confirmed identity, then retires it with lineage.</summary>
    private async Task MergeAsync(Guid projectId, Scene provisional, Scene target, ReconciliationCase rc, CancellationToken ct)
    {
        foreach (var rev in await Db.SceneRevisions.Where(r => r.SceneId == provisional.Id).ToListAsync(ct)) rev.SceneId = target.Id;
        foreach (var item in await Db.NarrativeItems.Where(i => i.SceneId == provisional.Id).ToListAsync(ct)) item.SceneId = target.Id;

        var targetLinks = (await Db.Relations.Where(r => r.SourceId == target.Id || r.TargetId == target.Id).Select(r => new { r.Type, r.SourceId, r.TargetId }).ToListAsync(ct))
            .Select(r => (r.Type, r.SourceId, r.TargetId)).ToHashSet();
        foreach (var rel in await Db.Relations.Where(r => r.ProjectId == projectId && (r.SourceId == provisional.Id || r.TargetId == provisional.Id) && r.Status == RelationStatus.Asserted).ToListAsync(ct))
        {
            var src = rel.SourceId == provisional.Id ? target.Id : rel.SourceId;
            var dst = rel.TargetId == provisional.Id ? target.Id : rel.TargetId;
            if (src == dst || targetLinks.Contains((rel.Type, src, dst))) { rel.Status = RelationStatus.Retired; continue; }
            if (!targetLinks.Add((rel.Type, src, dst))) continue;
            relations.Stage(projectId, rel.Type, src, rel.SourceType, dst, rel.TargetType, rel.Strength, rel.Origin, rel.Note);
            rel.Status = RelationStatus.Retired;
        }

        foreach (var b in await Db.ExternalBindings.Where(b => b.CanonicalId == provisional.Id).ToListAsync(ct))
        {
            var dup = await Db.ExternalBindings.AnyAsync(x => x.ConnectionId == b.ConnectionId && x.ExternalProjectKey == b.ExternalProjectKey && x.ExternalId == target.Id.ToString(), ct);
            if (dup) b.Status = BindingStatus.Superseded;
            else { b.CanonicalId = target.Id; b.ExternalId = target.Id.ToString(); }
        }

        // Accept the imported values onto the confirmed scene.
        target.Heading = provisional.Heading;
        target.Setting = provisional.Setting;
        target.LocationName = provisional.LocationName;
        target.TimeOfDay = provisional.TimeOfDay;
        target.SceneNumber = provisional.SceneNumber ?? target.SceneNumber;
        target.ContentFingerprint = provisional.ContentFingerprint;
        target.LatestRevisionId = provisional.LatestRevisionId;
        if (target.Status is SceneStatus.Retired or SceneStatus.Provisional)
        {
            target.Status = SceneStatus.Draft;
            await w.SetRetiredAsync(projectId, target.Id, false, ct);
        }

        Db.Provenance.Add(new ObjectProvenance
        {
            ProjectId = projectId,
            ObjectId = target.Id,
            ImportRunId = rc.ImportRunId,
            ParserVersion = "-",
            MappingVersion = FountainImportService.MappingVersion,
            MatchMethod = "human",
            FieldPaths = ["heading", "blocks"],
            Evidence = JsonSerializer.SerializeToDocument(new { reconciliationCaseId = rc.Id, mergedFrom = provisional.Id }),
            RecordedAt = w.Now,
        });

        provisional.Status = SceneStatus.Retired;
        provisional.LatestRevisionId = null;
        await w.SetRetiredAsync(projectId, provisional.Id, true, ct);
        relations.Stage(projectId, RelationTypes.MergedInto, provisional.Id, ObjectType.Scene, target.Id, ObjectType.Scene, RelationStrength.Strict, Origin.User, $"Reconciliation case {rc.Id}");
        w.Emit("ExternalRevisionAccepted", projectId, target.Id, target.Version + 1, new { changedFields = new[] { "heading", "blocks" }, via = "reconciliation" });
    }

    public async Task<ObjectProvenanceDto> ProvenanceAsync(Guid projectId, Guid objectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        if (!await Db.OntologyObjects.AnyAsync(o => o.ProjectId == projectId && o.Id == objectId, ct)) throw new NotFoundException("Object", objectId);
        var hidden = await relations.HiddenPrivateIdeasAsync(projectId, ct);
        if (hidden.Contains(objectId)) throw new NotFoundException("Object", objectId);
        var rows = await (from p in Db.Provenance.AsNoTracking()
                          where p.ProjectId == projectId && p.ObjectId == objectId
                          join a in Db.SourceArtifacts.AsNoTracking() on p.SourceArtifactId equals a.Id into aj
                          from a in aj.DefaultIfEmpty()
                          orderby p.RecordedAt descending
                          select new { p, a.FileName }).ToListAsync(ct);
        var records = rows.Select(r => new ProvenanceDto(r.p.Id, r.p.ImportRunId, r.FileName, r.p.ArtifactSha256, r.p.SourceRevision,
            r.p.ParserVersion, r.p.MappingVersion, r.p.MatchMethod, r.p.FieldPaths, r.p.Evidence.RootElement.Clone(), r.p.RecordedAt)).ToList();
        return new ObjectProvenanceDto(objectId, records.Count == 0 ? "native" : "imported", records);
    }

    private static ReconciliationCaseDto ToDto(ReconciliationCase c) => new(c.Id, c.ImportRunId, c.SourceOrdinal, c.SourceLabel, c.Reason,
        c.Candidates.RootElement.Clone(), c.Incoming.RootElement.Clone(), c.ProvisionalSceneId, c.Status.ToString(), c.Resolution?.ToString(),
        c.ResolvedSceneId, c.ResolvedBy, c.ResolvedAt, c.Version, c.CreatedAt);
}
