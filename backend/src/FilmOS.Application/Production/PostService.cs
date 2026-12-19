using FilmOS.Application.Common;
using FilmOS.Application.Narrative;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;
using FilmOS.Production;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Production;

public sealed record MediaAssetDto(Guid Id, string Kind, string Name, string Uri, string? Checksum, string? Codec, string? Resolution, string? FrameRate,
    long? DurationFrames, long? SizeBytes, Guid? ProxyOfId, Guid? TakeId, string? TakeLabel, Guid? ShotId, string? ShotNumber, int AssetVersion, string Status, long Version);

public sealed record UpsertMediaRequest(MediaKind? Kind, string? Name, string? Uri, string? Checksum, string? Codec, string? Resolution, string? FrameRate,
    long? DurationFrames, long? SizeBytes, Guid? ProxyOfId, Guid? TakeId, Guid? ShotId, int? AssetVersion, MediaStatus? Status, long? ExpectedVersion);

public sealed record ManifestEntry(string Name, string Uri, MediaKind? Kind, string? Checksum, string? Codec, string? Resolution, string? FrameRate,
    long? DurationFrames, long? SizeBytes, string? Slate, int? Take, string? Camera);

public sealed record ManifestIngestRequest(List<ManifestEntry> Entries);

public sealed record ManifestIngestResult(int Created, int LinkedToTakes, int Duplicates, IReadOnlyList<string> Unmatched);

public sealed record ReviewNoteDto(Guid Id, Guid? AssetId, string? AssetName, Guid? SequenceId, string? SequenceName, long? InFrame, long? OutFrame, string Text,
    string? Category, string Status, string? Author, DateTimeOffset CreatedAt, long Version);

public sealed record UpsertReviewNoteRequest(Guid? AssetId, Guid? SequenceId, long? InFrame, long? OutFrame, string? Text, string? Category, ReviewNoteStatus? Status, long? ExpectedVersion);

public sealed record PostTaskDto(Guid Id, string Kind, string Title, string Status, string? Assignee, DateOnly? DueDate, Guid? SceneId, string? SceneNumber,
    Guid? ShotId, string? ShotNumber, Guid? AssetId, string? Notes, bool Overdue, long Version);

public sealed record UpsertPostTaskRequest(PostTaskKind? Kind, string? Title, PostTaskStatus? Status, string? Assignee, DateOnly? DueDate, Guid? SceneId,
    Guid? ShotId, Guid? AssetId, string? Notes, long? ExpectedVersion);

public sealed record DeliverableDto(Guid Id, string Name, string Format, string? Resolution, string? AudioConfig, string? Language, string? VersionLabel,
    string? Destination, string Status, string? Checksum, Guid? AssetId, DateOnly? DueDate, string? ApprovedBy, string? Notes, long Version);

public sealed record UpsertDeliverableRequest(string? Name, string? Format, string? Resolution, string? AudioConfig, string? Language, string? VersionLabel,
    string? Destination, DeliverableStatus? Status, string? Checksum, Guid? AssetId, DateOnly? DueDate, string? ApprovedBy, string? Notes, long? ExpectedVersion);

public sealed record RightsRecordDto(Guid Id, string Item, string Kind, string? Licensor, string? Territory, string? Media, DateOnly? TermStart, DateOnly? TermEnd,
    string Status, decimal? Fee, string? EvidenceUri, string? Notes, string? Alert, long Version);

public sealed record UpsertRightsRequest(string? Item, string? Kind, string? Licensor, string? Territory, string? Media, DateOnly? TermStart, DateOnly? TermEnd,
    RightsStatus? Status, decimal? Fee, string? EvidenceUri, string? Notes, long? ExpectedVersion);

public sealed record PostOverviewDto(IReadOnlyDictionary<string, int> TasksByStatus, IReadOnlyDictionary<string, int> TasksByKind, int OverdueTasks,
    IReadOnlyDictionary<string, int> DeliverablesByStatus, int OpenNotes, int MediaAssets, int UnlinkedCameraOriginals, int RightsAlerts, IReadOnlyList<string> Alerts);

public sealed record TraceTake(TakeDto Take, IReadOnlyList<MediaAssetDto> Media);

public sealed record TraceShot(ShotDto Shot, IReadOnlyList<TraceTake> Takes);

public sealed record TraceClip(Guid SequenceId, string Sequence, string Label, string TrackId, long StartFrame, long DurationFrames, bool Placeholder);

public sealed record TraceSchedule(string Schedule, int DayNumber, DateOnly Date, string Status);

public sealed record SceneTraceDto(Guid SceneId, string? SceneNumber, string Title, string? Heading, string Status, int Revisions, IReadOnlyList<TraceShot> Shots,
    IReadOnlyList<TraceSchedule> Schedule, IReadOnlyList<TraceClip> Clips, int Requirements, IReadOnlyList<string> Gaps);

/// <summary>
/// Post Studio (spec §12): references to media (never camera originals), review notes by frame range, post tasks,
/// deliverable manifests and rights records. A rights record is evidence, not a clearance guarantee.
/// </summary>
public sealed class PostService(OntologyWriter w, ProjectAccess access, RelationService relations, RequestContext ctx, ShotService shots, SetService set)
{
    private FilmOsDbContext Db => w.Db;

    // ---------- Media ----------
    public async Task<IReadOnlyList<MediaAssetDto>> MediaAsync(Guid projectId, MediaKind? kind, Guid? takeId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Db.MediaAssets.AsNoTracking().Where(m => m.ProjectId == projectId);
        if (kind is { } k) q = q.Where(m => m.Kind == k);
        if (takeId is { } t) q = q.Where(m => m.TakeId == t);
        return await MediaDtosAsync(await q.OrderBy(m => m.Name).ToListAsync(ct), ct);
    }

    public async Task<MediaAssetDto> CreateMediaAsync(Guid projectId, UpsertMediaRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var m = w.Register(new MediaAsset
        {
            ProjectId = projectId, Kind = req.Kind ?? MediaKind.CameraOriginal, Name = Guard.Required(req.Name, "name", 300), Uri = ValidUri(req.Uri),
        });
        await ApplyMediaAsync(projectId, m, req, ct);
        w.Audit(projectId, "media.registered", m.Id, ObjectType.MediaAsset, new { m.Kind, m.Name });
        w.Emit("MediaAssetRegistered", projectId, m.Id, m.Version, new { kind = m.Kind.ToString() });
        await w.SaveAsync(ct);
        return (await MediaDtosAsync([m], ct))[0];
    }

    public async Task<MediaAssetDto> UpdateMediaAsync(Guid projectId, Guid id, UpsertMediaRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var m = await Db.MediaAssets.GetAsync(projectId, id, "Media asset", ct);
        Guard.ExpectVersion("Media asset", req.ExpectedVersion, m.Version);
        if (req.Name is not null) m.Name = Guard.Required(req.Name, "name", 300);
        if (req.Uri is not null) m.Uri = ValidUri(req.Uri);
        if (req.Kind is not null) m.Kind = req.Kind.Value;
        await ApplyMediaAsync(projectId, m, req, ct);
        w.Audit(projectId, "media.updated", id, ObjectType.MediaAsset, new { req.Status, req.AssetVersion });
        await w.SaveAsync(ct);
        return (await MediaDtosAsync([m], ct))[0];
    }

    private async Task ApplyMediaAsync(Guid projectId, MediaAsset m, UpsertMediaRequest req, CancellationToken ct)
    {
        if (req.Checksum is not null) m.Checksum = Guard.Optional(req.Checksum, "checksum", 128);
        if (req.Codec is not null) m.Codec = Guard.Optional(req.Codec, "codec", 64);
        if (req.Resolution is not null) m.Resolution = Guard.Optional(req.Resolution, "resolution", 32);
        if (req.FrameRate is not null) m.FrameRate = Guard.Optional(req.FrameRate, "frameRate", 16);
        if (req.DurationFrames is { } d) m.DurationFrames = d >= 0 ? d : throw new DomainValidationException("invalid_duration", "Duration cannot be negative.");
        if (req.SizeBytes is { } s) m.SizeBytes = s >= 0 ? s : throw new DomainValidationException("invalid_size", "Size cannot be negative.");
        if (req.AssetVersion is { } v) m.AssetVersion = v > 0 ? v : throw new DomainValidationException("invalid_version", "Asset versions start at 1.");
        if (req.Status is not null) m.Status = req.Status.Value;
        if (req.ShotId is { } sh) { await Db.Shots.AsNoTracking().GetAsync(projectId, sh, "Shot", ct); m.ShotId = sh; }
        if (req.TakeId is { } tk && tk != m.TakeId)
        {
            var take = await Db.Takes.AsNoTracking().GetAsync(projectId, tk, "Take", ct);
            m.TakeId = tk;
            m.ShotId ??= take.ShotId;
            relations.Stage(projectId, RelationTypes.Records, m.Id, ObjectType.MediaAsset, tk, ObjectType.Take, RelationStrength.Strict, Origin.User, null);
        }
        if (req.ProxyOfId is { } px && px != m.ProxyOfId)
        {
            if (px == m.Id) throw new DomainValidationException("self_proxy", "An asset cannot be its own proxy source.");
            await Db.MediaAssets.AsNoTracking().GetAsync(projectId, px, "Media asset", ct);
            m.ProxyOfId = px;
            relations.Stage(projectId, RelationTypes.Records, m.Id, ObjectType.MediaAsset, px, ObjectType.MediaAsset, RelationStrength.Strict, Origin.User, null);
        }
    }

    /// <summary>Ingest a media manifest (no file transfer). Entries link to takes by slate, take number and camera.</summary>
    public async Task<ManifestIngestResult> IngestManifestAsync(Guid projectId, ManifestIngestRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        if (req.Entries.Count > 5000) throw new DomainValidationException("manifest_too_large", "A manifest is limited to 5,000 entries per request.");
        var takes = await Db.Takes.AsNoTracking().Where(t => t.ProjectId == projectId).ToListAsync(ct);
        var existing = (await Db.MediaAssets.AsNoTracking().Where(m => m.ProjectId == projectId).Select(m => m.Uri).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        int created = 0, linked = 0, dupes = 0;
        var unmatched = new List<string>();
        foreach (var e in req.Entries)
        {
            var uri = ValidUri(e.Uri);
            if (!existing.Add(uri)) { dupes++; continue; }
            var m = w.Register(new MediaAsset
            {
                ProjectId = projectId, Kind = e.Kind ?? MediaKind.CameraOriginal, Name = Guard.Required(e.Name, "name", 300), Uri = uri,
                Checksum = e.Checksum, Codec = e.Codec, Resolution = e.Resolution, FrameRate = e.FrameRate, DurationFrames = e.DurationFrames, SizeBytes = e.SizeBytes,
            });
            created++;
            if (e.Slate is { } slate && e.Take is { } n)
            {
                var cam = string.IsNullOrWhiteSpace(e.Camera) ? null : e.Camera.Trim().ToUpperInvariant();
                var take = takes.FirstOrDefault(t => string.Equals(t.Slate, slate.Trim(), StringComparison.OrdinalIgnoreCase) && t.TakeNumber == n && (cam is null || t.Camera == cam));
                if (take is null) unmatched.Add($"{e.Name}: no take {slate}-{n}{(cam is null ? "" : $" on camera {cam}")}.");
                else
                {
                    m.TakeId = take.Id;
                    m.ShotId = take.ShotId;
                    relations.Stage(projectId, RelationTypes.Records, m.Id, ObjectType.MediaAsset, take.Id, ObjectType.Take, RelationStrength.Strict, Origin.Import, null);
                    linked++;
                }
            }
        }
        w.Audit(projectId, "media.manifest_ingested", null, null, new { created, linked, dupes, unmatched = unmatched.Count });
        w.Emit("MediaManifestIngested", projectId, null, null, new { created, linked });
        await w.SaveAsync(ct);
        return new ManifestIngestResult(created, linked, dupes, unmatched);
    }

    private static string ValidUri(string? uri)
    {
        var u = Guard.Required(uri, "uri", 2000);
        // References only: storage paths or URLs. Film OS never fetches or stores the media itself.
        if (!Uri.TryCreate(u, UriKind.Absolute, out var parsed) || parsed.Scheme is not ("https" or "http" or "s3" or "file" or "smb" or "nfs" or "gs" or "azure"))
            throw new DomainValidationException("invalid_uri", "Use an absolute storage URI (https, s3, gs, azure, smb, nfs or file).");
        return u;
    }

    // ---------- Review notes ----------
    public async Task<IReadOnlyList<ReviewNoteDto>> NotesAsync(Guid projectId, Guid? assetId, Guid? sequenceId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Db.ReviewNotes.AsNoTracking().Where(n => n.ProjectId == projectId);
        if (assetId is { } a) q = q.Where(n => n.AssetId == a);
        if (sequenceId is { } s) q = q.Where(n => n.SequenceId == s);
        return await NoteDtosAsync(await q.OrderBy(n => n.Status).ThenBy(n => n.InFrame).ToListAsync(ct), ct);
    }

    public async Task<ReviewNoteDto> AddNoteAsync(Guid projectId, UpsertReviewNoteRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        if (req.AssetId is null && req.SequenceId is null) throw new DomainValidationException("subject_required", "A review note refers to an asset or a sequence.");
        if (req.AssetId is { } a) await Db.MediaAssets.AsNoTracking().GetAsync(projectId, a, "Media asset", ct);
        if (req.SequenceId is { } s) await Db.EditorialSequences.AsNoTracking().GetAsync(projectId, s, "Editorial sequence", ct);
        if (req.InFrame is { } i && req.OutFrame is { } o && i > o) throw new DomainValidationException("invalid_range", "The in point must come before the out point.");
        var n = new ReviewNote
        {
            ProjectId = projectId, AssetId = req.AssetId, SequenceId = req.SequenceId, InFrame = req.InFrame, OutFrame = req.OutFrame,
            Text = Guard.Required(req.Text, "text", 4000), Category = Guard.Optional(req.Category, "category", 48), AuthorId = ctx.RequireUser(),
        };
        Db.ReviewNotes.Add(n);
        w.Audit(projectId, "review.note_added", req.AssetId, req.AssetId is null ? null : ObjectType.MediaAsset, new { req.SequenceId, req.InFrame });
        await w.SaveAsync(ct);
        return (await NoteDtosAsync([n], ct))[0];
    }

    public async Task<ReviewNoteDto> UpdateNoteAsync(Guid projectId, Guid id, UpsertReviewNoteRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var n = await Db.ReviewNotes.GetAsync(projectId, id, "Review note", ct);
        Guard.ExpectVersion("Review note", req.ExpectedVersion, n.Version);
        if (req.Text is not null) n.Text = Guard.Required(req.Text, "text", 4000);
        if (req.Category is not null) n.Category = Guard.Optional(req.Category, "category", 48);
        if (req.Status is not null) n.Status = req.Status.Value;
        if (req.InFrame is not null) n.InFrame = req.InFrame;
        if (req.OutFrame is not null) n.OutFrame = req.OutFrame;
        if (n.InFrame is { } i && n.OutFrame is { } o && i > o) throw new DomainValidationException("invalid_range", "The in point must come before the out point.");
        w.Audit(projectId, "review.note_updated", n.AssetId, null, new { id, req.Status });
        await w.SaveAsync(ct);
        return (await NoteDtosAsync([n], ct))[0];
    }

    // ---------- Tasks ----------
    public async Task<IReadOnlyList<PostTaskDto>> TasksAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        return await TaskDtosAsync(await Db.PostTasks.AsNoTracking().Where(t => t.ProjectId == projectId).ToListAsync(ct), ct);
    }

    public async Task<PostTaskDto> AddTaskAsync(Guid projectId, UpsertPostTaskRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var t = new PostTask { ProjectId = projectId, Kind = req.Kind ?? PostTaskKind.Other, Title = Guard.Required(req.Title, "title", 300) };
        await ApplyTaskAsync(projectId, t, req, ct);
        Db.PostTasks.Add(t);
        w.Audit(projectId, "post.task_added", null, null, new { t.Kind, t.Title });
        await w.SaveAsync(ct);
        return (await TaskDtosAsync([t], ct))[0];
    }

    public async Task<PostTaskDto> UpdateTaskAsync(Guid projectId, Guid id, UpsertPostTaskRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var t = await Db.PostTasks.GetAsync(projectId, id, "Post task", ct);
        Guard.ExpectVersion("Post task", req.ExpectedVersion, t.Version);
        if (req.Title is not null) t.Title = Guard.Required(req.Title, "title", 300);
        if (req.Kind is not null) t.Kind = req.Kind.Value;
        await ApplyTaskAsync(projectId, t, req, ct);
        w.Audit(projectId, "post.task_updated", null, null, new { id, req.Status });
        if (req.Status is not null) w.Emit("PostTaskStatusChanged", projectId, id, t.Version + 1, new { status = t.Status.ToString() });
        await w.SaveAsync(ct);
        return (await TaskDtosAsync([t], ct))[0];
    }

    private async Task ApplyTaskAsync(Guid projectId, PostTask t, UpsertPostTaskRequest req, CancellationToken ct)
    {
        if (req.Status is not null) t.Status = req.Status.Value;
        if (req.Assignee is not null) t.Assignee = Guard.Optional(req.Assignee, "assignee", 200);
        if (req.DueDate is not null) t.DueDate = req.DueDate;
        if (req.Notes is not null) t.Notes = Guard.Optional(req.Notes, "notes", 4000);
        if (req.SceneId is { } sc) { await Db.Scenes.AsNoTracking().GetAsync(projectId, sc, "Scene", ct); t.SceneId = sc; }
        if (req.ShotId is { } sh) { await Db.Shots.AsNoTracking().GetAsync(projectId, sh, "Shot", ct); t.ShotId = sh; }
        if (req.AssetId is { } a) { await Db.MediaAssets.AsNoTracking().GetAsync(projectId, a, "Media asset", ct); t.AssetId = a; }
    }

    // ---------- Deliverables ----------
    public async Task<IReadOnlyList<DeliverableDto>> DeliverablesAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        return (await Db.Deliverables.AsNoTracking().Where(d => d.ProjectId == projectId).OrderBy(d => d.DueDate).ThenBy(d => d.Name).ToListAsync(ct)).Select(ToDto).ToList();
    }

    public async Task<DeliverableDto> AddDeliverableAsync(Guid projectId, UpsertDeliverableRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var d = new Deliverable { ProjectId = projectId, Name = Guard.Required(req.Name, "name", 200), Format = Guard.Required(req.Format, "format", 200) };
        await ApplyDeliverableAsync(projectId, d, req, ct);
        Db.Deliverables.Add(d);
        w.Audit(projectId, "deliverable.added", null, null, new { d.Name, d.Format });
        await w.SaveAsync(ct);
        return ToDto(d);
    }

    public async Task<DeliverableDto> UpdateDeliverableAsync(Guid projectId, Guid id, UpsertDeliverableRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var d = await Db.Deliverables.GetAsync(projectId, id, "Deliverable", ct);
        Guard.ExpectVersion("Deliverable", req.ExpectedVersion, d.Version);
        if (req.Name is not null) d.Name = Guard.Required(req.Name, "name", 200);
        if (req.Format is not null) d.Format = Guard.Required(req.Format, "format", 200);
        await ApplyDeliverableAsync(projectId, d, req, ct);
        w.Audit(projectId, "deliverable.updated", null, null, new { id, req.Status });
        if (req.Status is not null) w.Emit("DeliverableStatusChanged", projectId, id, d.Version + 1, new { status = d.Status.ToString() });
        await w.SaveAsync(ct);
        return ToDto(d);
    }

    private async Task ApplyDeliverableAsync(Guid projectId, Deliverable d, UpsertDeliverableRequest req, CancellationToken ct)
    {
        if (req.Resolution is not null) d.Resolution = Guard.Optional(req.Resolution, "resolution", 32);
        if (req.AudioConfig is not null) d.AudioConfig = Guard.Optional(req.AudioConfig, "audioConfig", 64);
        if (req.Language is not null) d.Language = Guard.Optional(req.Language, "language", 32);
        if (req.VersionLabel is not null) d.VersionLabel = Guard.Optional(req.VersionLabel, "versionLabel", 64);
        if (req.Destination is not null) d.Destination = Guard.Optional(req.Destination, "destination", 200);
        if (req.Status is not null) d.Status = req.Status.Value;
        if (req.Checksum is not null) d.Checksum = Guard.Optional(req.Checksum, "checksum", 128);
        if (req.DueDate is not null) d.DueDate = req.DueDate;
        if (req.ApprovedBy is not null) d.ApprovedBy = Guard.Optional(req.ApprovedBy, "approvedBy", 200);
        if (req.Notes is not null) d.Notes = Guard.Optional(req.Notes, "notes", 4000);
        if (req.AssetId is { } a) { await Db.MediaAssets.AsNoTracking().GetAsync(projectId, a, "Media asset", ct); d.AssetId = a; }
    }

    // ---------- Rights ----------
    public async Task<IReadOnlyList<RightsRecordDto>> RightsAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var today = DateOnly.FromDateTime(w.Now.UtcDateTime);
        return (await Db.RightsRecords.AsNoTracking().Where(r => r.ProjectId == projectId).OrderBy(r => r.Item).ToListAsync(ct)).Select(r => ToDto(r, today)).ToList();
    }

    public async Task<RightsRecordDto> AddRightsAsync(Guid projectId, UpsertRightsRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var r = new RightsRecord { ProjectId = projectId, Item = Guard.Required(req.Item, "item", 300), Kind = Guard.Required(req.Kind, "kind", 64) };
        ApplyRights(r, req);
        Db.RightsRecords.Add(r);
        w.Audit(projectId, "rights.recorded", null, null, new { r.Item, r.Status });
        await w.SaveAsync(ct);
        return ToDto(r, DateOnly.FromDateTime(w.Now.UtcDateTime));
    }

    public async Task<RightsRecordDto> UpdateRightsAsync(Guid projectId, Guid id, UpsertRightsRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var r = await Db.RightsRecords.GetAsync(projectId, id, "Rights record", ct);
        Guard.ExpectVersion("Rights record", req.ExpectedVersion, r.Version);
        if (req.Item is not null) r.Item = Guard.Required(req.Item, "item", 300);
        if (req.Kind is not null) r.Kind = Guard.Required(req.Kind, "kind", 64);
        ApplyRights(r, req);
        w.Audit(projectId, "rights.updated", null, null, new { id, req.Status });
        await w.SaveAsync(ct);
        return ToDto(r, DateOnly.FromDateTime(w.Now.UtcDateTime));
    }

    private static void ApplyRights(RightsRecord r, UpsertRightsRequest req)
    {
        if (req.Licensor is not null) r.Licensor = Guard.Optional(req.Licensor, "licensor", 200);
        if (req.Territory is not null) r.Territory = Guard.Optional(req.Territory, "territory", 200);
        if (req.Media is not null) r.Media = Guard.Optional(req.Media, "media", 200);
        if (req.TermStart is not null) r.TermStart = req.TermStart;
        if (req.TermEnd is not null) r.TermEnd = req.TermEnd;
        if (r.TermStart is { } s && r.TermEnd is { } e && s > e) throw new DomainValidationException("invalid_term", "The term must start before it ends.");
        if (req.Status is not null) r.Status = req.Status.Value;
        if (req.Fee is { } f) r.Fee = f >= 0 ? f : throw new DomainValidationException("invalid_fee", "Fees cannot be negative.");
        if (req.EvidenceUri is not null) r.EvidenceUri = Guard.Optional(req.EvidenceUri, "evidenceUri", 2000);
        if (req.Notes is not null) r.Notes = Guard.Optional(req.Notes, "notes", 4000);
    }

    // ---------- Overview and trace ----------
    public async Task<PostOverviewDto> OverviewAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var today = DateOnly.FromDateTime(w.Now.UtcDateTime);
        var tasks = await Db.PostTasks.AsNoTracking().Where(t => t.ProjectId == projectId).ToListAsync(ct);
        var deliverables = await Db.Deliverables.AsNoTracking().Where(d => d.ProjectId == projectId).ToListAsync(ct);
        var rights = (await Db.RightsRecords.AsNoTracking().Where(r => r.ProjectId == projectId).ToListAsync(ct)).Select(r => ToDto(r, today)).ToList();
        var openNotes = await Db.ReviewNotes.CountAsync(n => n.ProjectId == projectId && n.Status == ReviewNoteStatus.Open, ct);
        var media = await Db.MediaAssets.AsNoTracking().Where(m => m.ProjectId == projectId).Select(m => new { m.Kind, m.TakeId }).ToListAsync(ct);
        var overdue = tasks.Count(t => t.DueDate < today && t.Status != PostTaskStatus.Approved);
        var alerts = new List<string>();
        if (overdue > 0) alerts.Add($"{overdue} post task(s) are past due.");
        alerts.AddRange(rights.Where(r => r.Alert is not null).Select(r => $"{r.Item}: {r.Alert}"));
        var unlinked = media.Count(m => m.Kind == MediaKind.CameraOriginal && m.TakeId is null);
        if (unlinked > 0) alerts.Add($"{unlinked} camera original(s) are not linked to a take.");
        foreach (var d in deliverables.Where(d => d.DueDate < today && d.Status is DeliverableStatus.Planned or DeliverableStatus.InProgress))
            alerts.Add($"Deliverable '{d.Name}' was due {d.DueDate:MMM d}.");
        return new PostOverviewDto(
            tasks.GroupBy(t => t.Status.ToString()).ToDictionary(g => g.Key, g => g.Count()),
            tasks.GroupBy(t => t.Kind.ToString()).ToDictionary(g => g.Key, g => g.Count()), overdue,
            deliverables.GroupBy(d => d.Status.ToString()).ToDictionary(g => g.Key, g => g.Count()), openNotes, media.Count, unlinked,
            rights.Count(r => r.Alert is not null), alerts);
    }

    /// <summary>Phase 6 gate: production records trace script → shot → take → media → editorial placement.</summary>
    public async Task<SceneTraceDto> TraceSceneAsync(Guid projectId, Guid sceneId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var scene = await Db.Scenes.AsNoTracking().GetAsync(projectId, sceneId, "Scene", ct);
        var revisions = await Db.SceneRevisions.CountAsync(r => r.SceneId == sceneId, ct);
        var shotList = await shots.ListAsync(projectId, sceneId, ct);
        var takeList = await set.TakesAsync(projectId, null, sceneId, null, ct);
        var takeIds = takeList.Select(t => t.Id).ToList();
        var media = await MediaDtosAsync(await Db.MediaAssets.AsNoTracking().Where(m => m.TakeId != null && takeIds.Contains(m.TakeId!.Value)).ToListAsync(ct), ct);
        var traced = shotList.Select(s => new TraceShot(s, takeList.Where(t => t.ShotId == s.Id).Select(t => new TraceTake(t, media.Where(m => m.TakeId == t.Id).ToList())).ToList())).ToList();
        var shotIds = shotList.Select(s => s.Id).ToList();
        var clipSources = new List<Guid>(shotIds) { sceneId };
        var clips = await (from c in Db.EditorialClips.AsNoTracking()
                           where c.ProjectId == projectId && c.SourceObjectId != null && clipSources.Contains(c.SourceObjectId!.Value)
                           join s in Db.EditorialSequences on c.SequenceId equals s.Id
                           orderby s.Name, c.StartFrame
                           select new TraceClip(s.Id, s.Name, c.Label, c.TrackId, c.StartFrame, c.DurationFrames, c.Placeholder)).ToListAsync(ct);
        var schedule = await (from x in Db.ScheduledWorks.AsNoTracking()
                              where x.ProjectId == projectId && x.SceneId == sceneId
                              join d in Db.ShootingDays on x.ShootingDayId equals d.Id
                              join v in Db.ScheduleVersions on x.ScheduleVersionId equals v.Id
                              orderby d.Date
                              select new TraceSchedule(v.Label, d.DayNumber, d.Date, x.Status.ToString())).ToListAsync(ct);
        var reqs = await Db.Requirements.CountAsync(r => r.SceneId == sceneId && r.ReviewState != ReviewState.Rejected, ct);
        var gaps = new List<string>();
        if (shotList.Count == 0) gaps.Add("No shots planned.");
        foreach (var s in traced.Where(t => t.Takes.Count == 0 && t.Shot.Status is not nameof(ShotStatus.Omitted))) gaps.Add($"Shot {s.Shot.Number} has no takes yet.");
        foreach (var t in traced.SelectMany(s => s.Takes).Where(t => t.Take.Status == nameof(TakeStatus.Circled) && t.Media.Count == 0))
            gaps.Add($"Circled take {t.Take.Slate}-{t.Take.TakeNumber} has no media reference.");
        if (clips.Count == 0) gaps.Add("Not placed in any PreCut sequence.");
        if (schedule.Count == 0) gaps.Add("Not scheduled.");
        return new SceneTraceDto(scene.Id, scene.SceneNumber, scene.Title, scene.Heading, scene.Status.ToString(), revisions, traced, schedule, clips, reqs, gaps);
    }

    // ---------- mapping ----------
    private async Task<IReadOnlyList<MediaAssetDto>> MediaDtosAsync(IReadOnlyList<MediaAsset> list, CancellationToken ct)
    {
        var takeIds = list.Where(m => m.TakeId != null).Select(m => m.TakeId!.Value).Distinct().ToList();
        var takes = await Db.Takes.AsNoTracking().Where(t => takeIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => $"{t.Slate}-{t.TakeNumber}{t.Camera}", ct);
        var shotIds = list.Where(m => m.ShotId != null).Select(m => m.ShotId!.Value).Distinct().ToList();
        var shotNumbers = await Db.Shots.AsNoTracking().Where(s => shotIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Number, ct);
        return list.Select(m => new MediaAssetDto(m.Id, m.Kind.ToString(), m.Name, m.Uri, m.Checksum, m.Codec, m.Resolution, m.FrameRate, m.DurationFrames, m.SizeBytes,
            m.ProxyOfId, m.TakeId, m.TakeId is { } t ? takes.GetValueOrDefault(t) : null, m.ShotId, m.ShotId is { } s ? shotNumbers.GetValueOrDefault(s) : null,
            m.AssetVersion, m.Status.ToString(), m.Version)).ToList();
    }

    private async Task<IReadOnlyList<ReviewNoteDto>> NoteDtosAsync(IReadOnlyList<ReviewNote> list, CancellationToken ct)
    {
        var assetIds = list.Where(n => n.AssetId != null).Select(n => n.AssetId!.Value).Distinct().ToList();
        var assets = await Db.MediaAssets.AsNoTracking().Where(a => assetIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Name, ct);
        var seqIds = list.Where(n => n.SequenceId != null).Select(n => n.SequenceId!.Value).Distinct().ToList();
        var seqs = await Db.EditorialSequences.AsNoTracking().Where(s => seqIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, ct);
        var authorIds = list.Where(n => n.AuthorId != null).Select(n => n.AuthorId!.Value).Distinct().ToList();
        var authors = await Db.Users.AsNoTracking().Where(u => authorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        return list.Select(n => new ReviewNoteDto(n.Id, n.AssetId, n.AssetId is { } a ? assets.GetValueOrDefault(a) : null, n.SequenceId,
            n.SequenceId is { } s ? seqs.GetValueOrDefault(s) : null, n.InFrame, n.OutFrame, n.Text, n.Category, n.Status.ToString(),
            n.AuthorId is { } u ? authors.GetValueOrDefault(u) : null, n.CreatedAt, n.Version)).ToList();
    }

    private async Task<IReadOnlyList<PostTaskDto>> TaskDtosAsync(IReadOnlyList<PostTask> list, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(w.Now.UtcDateTime);
        var sceneIds = list.Where(t => t.SceneId != null).Select(t => t.SceneId!.Value).Distinct().ToList();
        var scenes = await Db.Scenes.AsNoTracking().Where(s => sceneIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.SceneNumber, ct);
        var shotIds = list.Where(t => t.ShotId != null).Select(t => t.ShotId!.Value).Distinct().ToList();
        var shotNumbers = await Db.Shots.AsNoTracking().Where(s => shotIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Number, ct);
        return list.OrderBy(t => t.Status == PostTaskStatus.Approved).ThenBy(t => t.DueDate ?? DateOnly.MaxValue).ThenBy(t => t.Title)
            .Select(t => new PostTaskDto(t.Id, t.Kind.ToString(), t.Title, t.Status.ToString(), t.Assignee, t.DueDate, t.SceneId,
                t.SceneId is { } sc ? scenes.GetValueOrDefault(sc) : null, t.ShotId, t.ShotId is { } sh ? shotNumbers.GetValueOrDefault(sh) : null, t.AssetId, t.Notes,
                t.DueDate < today && t.Status != PostTaskStatus.Approved, t.Version)).ToList();
    }

    private static DeliverableDto ToDto(Deliverable d) => new(d.Id, d.Name, d.Format, d.Resolution, d.AudioConfig, d.Language, d.VersionLabel, d.Destination,
        d.Status.ToString(), d.Checksum, d.AssetId, d.DueDate, d.ApprovedBy, d.Notes, d.Version);

    private static RightsRecordDto ToDto(RightsRecord r, DateOnly today)
    {
        string? alert = null;
        if (r.Status is RightsStatus.Requested or RightsStatus.Negotiating) alert = "Not yet cleared.";
        else if (r.Status == RightsStatus.Denied) alert = "Denied: replace or remove the material.";
        else if (r.TermEnd is { } end && end < today) alert = $"Term ended {end:yyyy-MM-dd}.";
        else if (r.TermEnd is { } soon && soon <= today.AddDays(90)) alert = $"Term ends {soon:yyyy-MM-dd}.";
        return new RightsRecordDto(r.Id, r.Item, r.Kind, r.Licensor, r.Territory, r.Media, r.TermStart, r.TermEnd, r.Status.ToString(), r.Fee, r.EvidenceUri, r.Notes, alert, r.Version);
    }
}
