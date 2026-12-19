using System.Text.Json;
using System.Text.Json.Nodes;
using FilmOS.Application.Common;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Production;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Production;

public sealed record FrameRate(int Numerator, int Denominator)
{
    public double Fps => (double)Numerator / Denominator;
    public long ToFrames(double seconds) => (long)Math.Round(seconds * Numerator / Denominator, MidpointRounding.AwayFromZero);
    public double ToSeconds(long frames) => frames * (double)Denominator / Numerator;
}

public sealed record SequenceSummaryDto(Guid Id, string Name, string? Description, Guid? NarrativeVersionId, Guid? ParentId, FrameRate FrameRate, string State,
    long PictureFrames, double PictureSeconds, int ClipCount, long Version, DateTimeOffset UpdatedAt);

public sealed record ClipDto(Guid Id, string TrackId, long StartFrame, long DurationFrames, long SourceInFrame, Guid? SourceObjectId, string? SourceType,
    string? SourceTitle, string? SourceSubtitle, string Label, string? Text, int? Intensity, string? TransitionIn, int? IntendedOffsetFrames, bool Muted, bool Placeholder,
    IReadOnlyList<StoryboardFrame> Frames, long Version);

public sealed record SequenceIssue(string Severity, string Code, string Message, string? TrackId, Guid? ClipId);

public sealed record SequenceDetailDto(SequenceSummaryDto Sequence, IReadOnlyList<TrackDef> Tracks, IReadOnlyList<ClipDto> Clips, IReadOnlyList<SequenceIssue> Issues);

public sealed record CreateSequenceRequest(string Name, string? Description, Guid? NarrativeVersionId, int? DefaultSceneSeconds, int? FrameRateNumerator, int? FrameRateDenominator);

public sealed record DuplicateSequenceRequest(string Name, string? Description);

public sealed record UpdateSequenceRequest(string? Name, string? Description, SequenceState? State, List<TrackDef>? Tracks, long? ExpectedVersion);

public sealed record UpsertClipRequest(string? TrackId, long? StartFrame, long? DurationFrames, long? SourceInFrame, Guid? SourceObjectId, string? Label,
    string? Text, int? Intensity, string? TransitionIn, int? IntendedOffsetFrames, bool? Muted, bool? Placeholder, bool? Ripple, bool ClearSource = false, long? ExpectedVersion = null);

public sealed record SplitClipRequest(long AtFrame, long? ExpectedVersion);

public sealed record CompareEntry(Guid? SourceObjectId, string Label, long? FramesA, long? FramesB, int? OrderA, int? OrderB);

public sealed record SequenceComparisonDto(SequenceSummaryDto A, SequenceSummaryDto B, double DeltaSeconds, IReadOnlyList<CompareEntry> Picture);

public sealed record OtioExportDto(string FileName, string Otio, IReadOnlyList<string> Warnings);

/// <summary>
/// PreCut (spec §8): paper edit and previsualisation. Clips reference scenes or shots; a repeated scene is another clip.
/// All times are integer frames at the sequence's rational frame rate.
/// </summary>
public sealed class EditorialService(OntologyWriter w, ProjectAccess access)
{
    private FilmOsDbContext Db => w.Db;

    private static readonly HashSet<TrackKind> Exclusive = [TrackKind.Picture, TrackKind.Insert, TrackKind.Dialogue, TrackKind.Emotion];

    public static List<TrackDef> DefaultTracks() =>
    [
        new("V1", TrackKind.Picture, "Picture"),
        new("V2", TrackKind.Insert, "Inserts and titles"),
        new("A1", TrackKind.Dialogue, "Dialogue / VO"),
        new("A2", TrackKind.Music, "Music"),
        new("A3", TrackKind.Effects, "Effects"),
        new("A4", TrackKind.Atmosphere, "Atmosphere"),
        new("M1", TrackKind.Markers, "Markers"),
        new("E1", TrackKind.Emotion, "Emotion"),
    ];

    public async Task<IReadOnlyList<SequenceSummaryDto>> ListAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var seqs = await Db.EditorialSequences.AsNoTracking().Where(s => s.ProjectId == projectId).OrderBy(s => s.CreatedAt).ToListAsync(ct);
        var ids = seqs.Select(s => s.Id).ToList();
        var clips = await Db.EditorialClips.AsNoTracking().Where(c => ids.Contains(c.SequenceId)).ToListAsync(ct);
        return seqs.Select(s => Summary(s, clips.Where(c => c.SequenceId == s.Id).ToList())).ToList();
    }

    public async Task<SequenceDetailDto> GetAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var seq = await Db.EditorialSequences.AsNoTracking().GetAsync(projectId, id, "Editorial sequence", ct);
        var clips = await Db.EditorialClips.AsNoTracking().Where(c => c.SequenceId == id).OrderBy(c => c.TrackId).ThenBy(c => c.StartFrame).ToListAsync(ct);
        return new SequenceDetailDto(Summary(seq, clips), seq.Tracks, await ClipDtosAsync(projectId, clips, ct), Validate(seq, clips));
    }

    public async Task<SequenceDetailDto> CreateAsync(Guid projectId, CreateSequenceRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var project = await Db.Projects.AsNoTracking().FirstAsync(p => p.Id == projectId, ct);
        var seq = new EditorialSequence
        {
            ProjectId = projectId,
            Name = Guard.Required(req.Name, "name", 200),
            Description = Guard.Optional(req.Description, "description", 2000),
            FrameRateNumerator = req.FrameRateNumerator ?? project.FrameRateNumerator,
            FrameRateDenominator = req.FrameRateDenominator ?? project.FrameRateDenominator,
            Tracks = DefaultTracks(),
        };
        if (seq.FrameRateNumerator <= 0 || seq.FrameRateDenominator <= 0) throw new DomainValidationException("invalid_frame_rate", "Frame rate must be positive.");
        Db.EditorialSequences.Add(seq);
        if (req.NarrativeVersionId is { } nvId)
        {
            await Db.NarrativeVersions.AsNoTracking().GetAsync(projectId, nvId, "Narrative version", ct);
            seq.NarrativeVersionId = nvId;
            var rate = new FrameRate(seq.FrameRateNumerator, seq.FrameRateDenominator);
            var items = await (from i in Db.NarrativeItems.AsNoTracking()
                               where i.NarrativeVersionId == nvId
                               join s in Db.Scenes on i.SceneId equals s.Id into sj
                               from s in sj.DefaultIfEmpty()
                               orderby i.OrderKey
                               select new { i, Scene = s }).ToListAsync(ct);
            long cursor = 0;
            var fallback = Math.Clamp(req.DefaultSceneSeconds ?? 60, 1, 3600);
            foreach (var x in items)
            {
                var seconds = x.i.EstimatedDurationSeconds ?? x.Scene?.EstimatedDurationSeconds ?? fallback;
                var frames = Math.Max(1, rate.ToFrames(seconds));
                var isScene = x.Scene is not null;
                Db.EditorialClips.Add(new EditorialClip
                {
                    ProjectId = projectId, SequenceId = seq.Id, TrackId = isScene ? "V1" : "V2", StartFrame = cursor, DurationFrames = frames,
                    SourceObjectId = x.Scene?.Id, SourceType = isScene ? nameof(ObjectType.Scene) : null,
                    Label = x.i.Label ?? x.Scene?.Title ?? "Provisional card", Text = isScene ? null : x.i.Label,
                });
                cursor += frames;
            }
        }
        w.Audit(projectId, "sequence.created", null, null, new { sequenceId = seq.Id, seq.Name, req.NarrativeVersionId });
        w.Emit("EditorialSequenceCreated", projectId, seq.Id, seq.Version);
        await w.SaveAsync(ct);
        return await GetAsync(projectId, seq.Id, ct);
    }

    /// <summary>Alternate cut: copies tracks and clips; the source stays untouched.</summary>
    public async Task<SequenceDetailDto> DuplicateAsync(Guid projectId, Guid id, DuplicateSequenceRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var src = await Db.EditorialSequences.AsNoTracking().GetAsync(projectId, id, "Editorial sequence", ct);
        var copy = new EditorialSequence
        {
            ProjectId = projectId, Name = Guard.Required(req.Name, "name", 200), Description = req.Description ?? src.Description, ParentId = src.Id,
            NarrativeVersionId = src.NarrativeVersionId, FrameRateNumerator = src.FrameRateNumerator, FrameRateDenominator = src.FrameRateDenominator,
            Tracks = src.Tracks.ToList(),
        };
        Db.EditorialSequences.Add(copy);
        foreach (var c in await Db.EditorialClips.AsNoTracking().Where(c => c.SequenceId == id).ToListAsync(ct))
        {
            c.Id = Ids.New();
            c.SequenceId = copy.Id;
            c.Version = 1;
            Db.EditorialClips.Add(c);
        }
        w.Audit(projectId, "sequence.duplicated", null, null, new { from = id, to = copy.Id });
        await w.SaveAsync(ct);
        return await GetAsync(projectId, copy.Id, ct);
    }

    public async Task<SequenceDetailDto> UpdateAsync(Guid projectId, Guid id, UpdateSequenceRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var seq = await Db.EditorialSequences.GetAsync(projectId, id, "Editorial sequence", ct);
        Guard.ExpectVersion("Editorial sequence", req.ExpectedVersion, seq.Version);
        if (seq.State == SequenceState.Locked && req.State is not SequenceState.Draft and not SequenceState.Archived)
            throw new ConflictException("sequence_locked", "This cut is locked. Duplicate it or unlock it first.");
        if (req.Name is not null) seq.Name = Guard.Required(req.Name, "name", 200);
        if (req.Description is not null) seq.Description = Guard.Optional(req.Description, "description", 2000);
        if (req.State is not null) seq.State = req.State.Value;
        if (req.Tracks is not null)
        {
            var ids = req.Tracks.Select(t => t.Id).ToList();
            if (ids.Distinct().Count() != ids.Count || ids.Any(i => string.IsNullOrWhiteSpace(i) || i.Length > 32))
                throw new DomainValidationException("invalid_tracks", "Track IDs must be unique and at most 32 characters.");
            var removed = seq.Tracks.Select(t => t.Id).Except(ids).ToList();
            if (removed.Count > 0 && await Db.EditorialClips.AnyAsync(c => c.SequenceId == id && removed.Contains(c.TrackId), ct))
                throw new DomainValidationException("track_not_empty", "Remove the clips on a track before deleting it.");
            seq.Tracks = req.Tracks;
        }
        w.Audit(projectId, "sequence.updated", null, null, new { sequenceId = id, req.Name, req.State });
        await w.SaveAsync(ct);
        return await GetAsync(projectId, id, ct);
    }

    public async Task<SequenceDetailDto> AddClipAsync(Guid projectId, Guid sequenceId, UpsertClipRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var seq = await EditableAsync(projectId, sequenceId, ct);
        var track = Track(seq, req.TrackId ?? throw new DomainValidationException("track_required", "Choose a track."));
        var clip = new EditorialClip { ProjectId = projectId, SequenceId = sequenceId, TrackId = track.Id, Label = "" };
        await ApplyAsync(projectId, seq, clip, req, isNew: true, ct);
        var clips = await Db.EditorialClips.Where(c => c.SequenceId == sequenceId).ToListAsync(ct);
        if (req.Ripple == true)
            foreach (var c in clips.Where(c => c.TrackId == clip.TrackId && c.StartFrame >= clip.StartFrame)) c.StartFrame += clip.DurationFrames;
        EnsureNoOverlap(track, clips.Append(clip));
        Db.EditorialClips.Add(clip);
        w.Audit(projectId, "clip.added", clip.SourceObjectId, null, new { sequenceId, clip.TrackId, clip.StartFrame, clip.DurationFrames });
        await w.SaveAsync(ct);
        return await GetAsync(projectId, sequenceId, ct);
    }

    public async Task<SequenceDetailDto> UpdateClipAsync(Guid projectId, Guid sequenceId, Guid clipId, UpsertClipRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var seq = await EditableAsync(projectId, sequenceId, ct);
        var clips = await Db.EditorialClips.Where(c => c.SequenceId == sequenceId).ToListAsync(ct);
        var clip = clips.FirstOrDefault(c => c.Id == clipId) ?? throw new NotFoundException("Clip", clipId);
        Guard.ExpectVersion("Clip", req.ExpectedVersion, clip.Version);
        var oldTrack = clip.TrackId;
        var oldEnd = clip.StartFrame + clip.DurationFrames;
        await ApplyAsync(projectId, seq, clip, req, isNew: false, ct);
        var track = Track(seq, clip.TrackId);
        if (req.Ripple == true && oldTrack == clip.TrackId)
        {
            var delta = clip.StartFrame + clip.DurationFrames - oldEnd;
            foreach (var c in clips.Where(c => c.Id != clip.Id && c.TrackId == clip.TrackId && c.StartFrame >= oldEnd)) c.StartFrame += delta;
            if (clips.Any(c => c.StartFrame < 0)) throw new DomainValidationException("ripple_before_zero", "Ripple would move clips before the start of the sequence.");
        }
        EnsureNoOverlap(track, clips);
        w.Audit(projectId, "clip.updated", clip.SourceObjectId, null, new { sequenceId, clipId, clip.TrackId, clip.StartFrame, clip.DurationFrames, req.Ripple });
        await w.SaveAsync(ct);
        return await GetAsync(projectId, sequenceId, ct);
    }

    public async Task<SequenceDetailDto> SplitClipAsync(Guid projectId, Guid sequenceId, Guid clipId, SplitClipRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await EditableAsync(projectId, sequenceId, ct);
        var clip = await Db.EditorialClips.FirstOrDefaultAsync(c => c.SequenceId == sequenceId && c.Id == clipId, ct) ?? throw new NotFoundException("Clip", clipId);
        Guard.ExpectVersion("Clip", req.ExpectedVersion, clip.Version);
        var offset = req.AtFrame - clip.StartFrame;
        if (offset <= 0 || offset >= clip.DurationFrames) throw new DomainValidationException("split_outside_clip", "The split point must fall inside the clip.");
        var right = new EditorialClip
        {
            ProjectId = projectId, SequenceId = sequenceId, TrackId = clip.TrackId, StartFrame = req.AtFrame, DurationFrames = clip.DurationFrames - offset,
            SourceInFrame = clip.SourceInFrame + offset, SourceObjectId = clip.SourceObjectId, SourceType = clip.SourceType, Label = clip.Label, Text = clip.Text,
            Intensity = clip.Intensity, Muted = clip.Muted, Placeholder = clip.Placeholder,
        };
        clip.DurationFrames = offset;
        Db.EditorialClips.Add(right);
        w.Audit(projectId, "clip.split", clip.SourceObjectId, null, new { sequenceId, clipId, req.AtFrame });
        await w.SaveAsync(ct);
        return await GetAsync(projectId, sequenceId, ct);
    }

    public async Task<SequenceDetailDto> DeleteClipAsync(Guid projectId, Guid sequenceId, Guid clipId, bool ripple, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await EditableAsync(projectId, sequenceId, ct);
        var clips = await Db.EditorialClips.Where(c => c.SequenceId == sequenceId).ToListAsync(ct);
        var clip = clips.FirstOrDefault(c => c.Id == clipId) ?? throw new NotFoundException("Clip", clipId);
        if (ripple)
            foreach (var c in clips.Where(c => c.TrackId == clip.TrackId && c.StartFrame >= clip.StartFrame + clip.DurationFrames)) c.StartFrame -= clip.DurationFrames;
        Db.EditorialClips.Remove(clip);
        w.Audit(projectId, "clip.removed", clip.SourceObjectId, null, new { sequenceId, clipId, ripple });
        await w.SaveAsync(ct);
        return await GetAsync(projectId, sequenceId, ct);
    }

    /// <summary>Compare two cuts: picture order and per-placement duration. Screenplay order is never touched.</summary>
    public async Task<SequenceComparisonDto> CompareAsync(Guid projectId, Guid a, Guid b, CancellationToken ct)
    {
        var da = await GetAsync(projectId, a, ct);
        var dbb = await GetAsync(projectId, b, ct);
        static List<ClipDto> Pic(SequenceDetailDto d) => d.Clips.Where(c => d.Tracks.Any(t => t.Id == c.TrackId && t.Kind == TrackKind.Picture)).OrderBy(c => c.StartFrame).ToList();
        var pa = Pic(da);
        var pb = Pic(dbb);
        var entries = new List<CompareEntry>();
        var usedB = new HashSet<Guid>();
        for (var i = 0; i < pa.Count; i++)
        {
            var c = pa[i];
            var j = pb.FindIndex(x => !usedB.Contains(x.Id) && (c.SourceObjectId is not null ? x.SourceObjectId == c.SourceObjectId : x.Label == c.Label));
            if (j >= 0) usedB.Add(pb[j].Id);
            entries.Add(new CompareEntry(c.SourceObjectId, c.SourceTitle ?? c.Label, c.DurationFrames, j >= 0 ? pb[j].DurationFrames : null, i + 1, j >= 0 ? j + 1 : null));
        }
        for (var j = 0; j < pb.Count; j++)
            if (!usedB.Contains(pb[j].Id))
                entries.Add(new CompareEntry(pb[j].SourceObjectId, pb[j].SourceTitle ?? pb[j].Label, null, pb[j].DurationFrames, null, j + 1));
        return new SequenceComparisonDto(da.Sequence, dbb.Sequence, dbb.Sequence.PictureSeconds - da.Sequence.PictureSeconds, entries);
    }

    /// <summary>OpenTimelineIO JSON with placeholder references and an explicit list of lossy mappings (spec §8, §37).</summary>
    public async Task<OtioExportDto> ExportOtioAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        var d = await GetAsync(projectId, id, ct);
        var rate = d.Sequence.FrameRate;
        var warnings = new List<string>();
        JsonObject Rt(long v) => new() { ["OTIO_SCHEMA"] = "RationalTime.1", ["rate"] = rate.Fps, ["value"] = (double)v };
        JsonObject Range(long start, long dur) => new() { ["OTIO_SCHEMA"] = "TimeRange.1", ["start_time"] = Rt(start), ["duration"] = Rt(dur) };
        JsonObject Meta(object o) => new() { ["filmos"] = JsonSerializer.SerializeToNode(o, new JsonSerializerOptions(JsonSerializerDefaults.Web)) };

        var children = new JsonArray();
        var markers = new JsonArray();
        foreach (var track in d.Tracks)
        {
            var clips = d.Clips.Where(c => c.TrackId == track.Id).OrderBy(c => c.StartFrame).ToList();
            if (track.Kind is TrackKind.Markers)
            {
                foreach (var m in clips)
                    markers.Add(new JsonObject
                    {
                        ["OTIO_SCHEMA"] = "Marker.2", ["name"] = m.Label, ["color"] = "RED", ["comment"] = m.Text ?? "",
                        ["marked_range"] = Range(m.StartFrame, m.DurationFrames), ["metadata"] = Meta(new { clipId = m.Id }),
                    });
                continue;
            }
            if (track.Kind is TrackKind.Emotion)
            {
                if (clips.Count > 0) warnings.Add($"Emotion overlay ({clips.Count} span(s)) has no OTIO equivalent; kept in timeline metadata only.");
                continue;
            }
            // OTIO tracks are strictly sequential: overlapping layers become extra tracks.
            var layers = new List<List<ClipDto>>();
            foreach (var c in clips)
            {
                var layer = layers.FirstOrDefault(l => l[^1].StartFrame + l[^1].DurationFrames <= c.StartFrame);
                if (layer is null) layers.Add(layer = []);
                layer.Add(c);
            }
            if (layers.Count > 1) warnings.Add($"Track '{track.Name}' has overlapping clips; exported as {layers.Count} stacked tracks.");
            for (var li = 0; li < Math.Max(1, layers.Count); li++)
            {
                var items = new JsonArray();
                long cursor = 0;
                ClipDto? prev = null;
                foreach (var c in layers.Count == 0 ? new List<ClipDto>() : layers[li])
                {
                    if (c.StartFrame > cursor)
                        items.Add(new JsonObject { ["OTIO_SCHEMA"] = "Gap.1", ["name"] = "", ["source_range"] = Range(0, c.StartFrame - cursor) });
                    if (c.TransitionIn is { } tr && tr.StartsWith("dissolve", StringComparison.OrdinalIgnoreCase))
                    {
                        var len = int.TryParse(tr.Split(':').ElementAtOrDefault(1), out var n) ? n : (int)Math.Round(rate.Fps);
                        if (prev is not null && prev.StartFrame + prev.DurationFrames == c.StartFrame)
                            items.Add(new JsonObject { ["OTIO_SCHEMA"] = "Transition.1", ["name"] = "Dissolve", ["transition_type"] = "SMPTE_Dissolve", ["in_offset"] = Rt(len / 2), ["out_offset"] = Rt(len - len / 2) });
                        else warnings.Add($"Dissolve into '{c.Label}' has no adjacent outgoing clip; transition omitted.");
                    }
                    if (c.IntendedOffsetFrames is { } off && off != 0)
                        warnings.Add($"'{c.Label}' has a conceptual {(off < 0 ? "J" : "L")}-cut offset of {Math.Abs(off)} frames; exported as metadata only.");
                    items.Add(new JsonObject
                    {
                        ["OTIO_SCHEMA"] = "Clip.2",
                        ["name"] = c.Label,
                        ["source_range"] = Range(c.SourceInFrame, c.DurationFrames),
                        ["media_references"] = new JsonObject
                        {
                            ["DEFAULT_MEDIA"] = new JsonObject
                            {
                                ["OTIO_SCHEMA"] = "MissingReference.1", ["name"] = c.SourceTitle ?? c.Label,
                                ["metadata"] = Meta(new { placeholder = true, c.SourceObjectId, c.SourceType }),
                            },
                        },
                        ["active_media_reference_key"] = "DEFAULT_MEDIA",
                        ["enabled"] = !c.Muted,
                        ["metadata"] = Meta(new { clipId = c.Id, c.Placeholder, c.Text, c.Intensity, c.IntendedOffsetFrames }),
                    });
                    cursor = c.StartFrame + c.DurationFrames;
                    prev = c;
                }
                children.Add(new JsonObject
                {
                    ["OTIO_SCHEMA"] = "Track.1",
                    ["name"] = li == 0 ? track.Name : $"{track.Name} (layer {li + 1})",
                    ["kind"] = track.Kind is TrackKind.Picture or TrackKind.Insert ? "Video" : "Audio",
                    ["enabled"] = !track.Muted,
                    ["children"] = items,
                    ["markers"] = new JsonArray(),
                    ["metadata"] = Meta(new { trackId = track.Id, trackKind = track.Kind.ToString(), hidden = track.Hidden }),
                });
            }
        }
        if (markers.Count > 0 && children.FirstOrDefault(c => c?["kind"]?.GetValue<string>() == "Video") is JsonObject firstVideo)
            firstVideo["markers"] = markers;
        if (d.Clips.Any(c => c.Placeholder)) warnings.Add("Placeholder clips are exported with MissingReference media; relink in the editor.");

        var timeline = new JsonObject
        {
            ["OTIO_SCHEMA"] = "Timeline.1",
            ["name"] = d.Sequence.Name,
            ["global_start_time"] = Rt(0),
            ["metadata"] = Meta(new
            {
                exporter = "filmos-precut/0.1.0", sequenceId = d.Sequence.Id, d.Sequence.NarrativeVersionId,
                emotion = d.Clips.Where(c => d.Tracks.Any(t => t.Id == c.TrackId && t.Kind == TrackKind.Emotion))
                    .Select(c => new { c.StartFrame, c.DurationFrames, c.Intensity, c.Label }),
            }),
            ["tracks"] = new JsonObject { ["OTIO_SCHEMA"] = "Stack.1", ["name"] = "tracks", ["children"] = children },
        };
        var safe = string.Concat(d.Sequence.Name.Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '-')).Trim('-');
        return new OtioExportDto($"{(safe.Length == 0 ? "sequence" : safe)}.otio", timeline.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), warnings);
    }

    // ---------- helpers ----------
    private async Task<EditorialSequence> EditableAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        var seq = await Db.EditorialSequences.GetAsync(projectId, id, "Editorial sequence", ct);
        if (seq.State != SequenceState.Draft) throw new ConflictException("sequence_locked", "This cut is locked. Duplicate it to try alternatives.");
        return seq;
    }

    private static TrackDef Track(EditorialSequence seq, string trackId) =>
        seq.Tracks.FirstOrDefault(t => t.Id == trackId) ?? throw new DomainValidationException("unknown_track", $"Track '{trackId}' does not exist in this sequence.");

    private async Task ApplyAsync(Guid projectId, EditorialSequence seq, EditorialClip clip, UpsertClipRequest req, bool isNew, CancellationToken ct)
    {
        if (req.TrackId is not null) clip.TrackId = Track(seq, req.TrackId).Id;
        if (req.StartFrame is { } s) clip.StartFrame = s >= 0 ? s : throw new DomainValidationException("invalid_start", "Clips cannot start before frame 0.");
        if (req.DurationFrames is { } d) clip.DurationFrames = d >= 0 ? d : throw new DomainValidationException("invalid_duration", "Duration cannot be negative.");
        if (req.SourceInFrame is { } si) clip.SourceInFrame = si >= 0 ? si : throw new DomainValidationException("invalid_source_in", "Source in cannot be negative.");
        if (req.ClearSource) { clip.SourceObjectId = null; clip.SourceType = null; }
        if (req.SourceObjectId is { } src)
        {
            var reg = await Db.OntologyObjects.AsNoTracking().FirstOrDefaultAsync(o => o.ProjectId == projectId && o.Id == src, ct) ?? throw new NotFoundException("Object", src);
            if (reg.ObjectType is not (ObjectType.Scene or ObjectType.Shot or ObjectType.MediaAsset))
                throw new DomainValidationException("invalid_clip_source", "A clip can reference a scene, a shot or a media asset.");
            clip.SourceObjectId = src;
            clip.SourceType = reg.ObjectType.ToString();
            clip.Placeholder = reg.ObjectType != ObjectType.MediaAsset;
        }
        if (req.Label is not null) clip.Label = Guard.Required(req.Label, "label", 300);
        if (req.Text is not null) clip.Text = Guard.Optional(req.Text, "text", 2000);
        if (req.Intensity is { } i) clip.Intensity = Math.Clamp(i, -5, 5);
        if (req.TransitionIn is not null) clip.TransitionIn = string.IsNullOrWhiteSpace(req.TransitionIn) ? null : req.TransitionIn.Trim();
        if (req.IntendedOffsetFrames is not null) clip.IntendedOffsetFrames = req.IntendedOffsetFrames;
        if (req.Muted is not null) clip.Muted = req.Muted.Value;
        if (req.Placeholder is not null) clip.Placeholder = req.Placeholder.Value;
        if (isNew)
        {
            if (req.DurationFrames is null) clip.DurationFrames = new FrameRate(seq.FrameRateNumerator, seq.FrameRateDenominator).ToFrames(5);
            if (string.IsNullOrWhiteSpace(clip.Label))
                clip.Label = clip.SourceObjectId is { } sid
                    ? await Db.Scenes.Where(x => x.Id == sid).Select(x => x.Title).FirstOrDefaultAsync(ct)
                      ?? await Db.Shots.Where(x => x.Id == sid).Select(x => "Shot " + x.Number).FirstOrDefaultAsync(ct) ?? "Clip"
                    : "Cue";
        }
        if (Track(seq, clip.TrackId).Kind != TrackKind.Markers && clip.DurationFrames == 0)
            throw new DomainValidationException("zero_duration", "Only markers may have zero duration.");
    }

    /// <summary>Gap and overlap rules depend on track kind (spec §8): picture, insert, dialogue and emotion are exclusive.</summary>
    private static void EnsureNoOverlap(TrackDef track, IEnumerable<EditorialClip> all)
    {
        if (!Exclusive.Contains(track.Kind)) return;
        var clips = all.Where(c => c.TrackId == track.Id).OrderBy(c => c.StartFrame).ToList();
        for (var i = 1; i < clips.Count; i++)
            if (clips[i - 1].StartFrame + clips[i - 1].DurationFrames > clips[i].StartFrame)
                throw new DomainValidationException("clip_overlap", $"Clips overlap on '{track.Name}'. Use ripple, trim, or another track.")
                    .With("clipIds", new[] { clips[i - 1].Id, clips[i].Id });
    }

    private static List<SequenceIssue> Validate(EditorialSequence seq, List<EditorialClip> clips)
    {
        var issues = new List<SequenceIssue>();
        foreach (var t in seq.Tracks.Where(t => t.Kind == TrackKind.Picture))
        {
            var pic = clips.Where(c => c.TrackId == t.Id).OrderBy(c => c.StartFrame).ToList();
            long cursor = 0;
            foreach (var c in pic)
            {
                if (c.StartFrame > cursor) issues.Add(new("info", "gap", $"Gap of {c.StartFrame - cursor} frames before '{c.Label}'.", t.Id, c.Id));
                cursor = Math.Max(cursor, c.StartFrame + c.DurationFrames);
            }
        }
        foreach (var c in clips.Where(c => c.IntendedOffsetFrames is not null && c.IntendedOffsetFrames != 0 && c.Placeholder))
            issues.Add(new("info", "conceptual_split_edit", $"'{c.Label}' carries an intended split-edit offset; it is shown conceptually until media exists.", c.TrackId, c.Id));
        foreach (var c in clips.Where(c => c.SourceObjectId is null && seq.Tracks.Any(t => t.Id == c.TrackId && t.Kind == TrackKind.Picture)))
            issues.Add(new("warning", "unlinked_picture", $"'{c.Label}' on the picture track does not reference a scene or shot.", c.TrackId, c.Id));
        return issues;
    }

    private static SequenceSummaryDto Summary(EditorialSequence s, List<EditorialClip> clips)
    {
        var rate = new FrameRate(s.FrameRateNumerator, s.FrameRateDenominator);
        var pictureTracks = s.Tracks.Where(t => t.Kind is TrackKind.Picture or TrackKind.Insert).Select(t => t.Id).ToHashSet();
        var end = clips.Where(c => pictureTracks.Contains(c.TrackId)).Select(c => c.StartFrame + c.DurationFrames).DefaultIfEmpty(0).Max();
        return new SequenceSummaryDto(s.Id, s.Name, s.Description, s.NarrativeVersionId, s.ParentId, rate, s.State.ToString(), end, Math.Round(rate.ToSeconds(end), 2),
            clips.Count, s.Version, s.UpdatedAt);
    }

    private async Task<IReadOnlyList<ClipDto>> ClipDtosAsync(Guid projectId, List<EditorialClip> clips, CancellationToken ct)
    {
        var ids = clips.Where(c => c.SourceObjectId is not null).Select(c => c.SourceObjectId!.Value).Distinct().ToList();
        var scenes = await Db.Scenes.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var shotsById = await Db.Shots.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var sceneIds = scenes.Keys.ToList();
        var sceneShots = (await Db.Shots.AsNoTracking().Where(s => sceneIds.Contains(s.SceneId) && s.Status != ShotStatus.Omitted).ToListAsync(ct))
            .GroupBy(s => s.SceneId).ToDictionary(g => g.Key, g => g.OrderBy(s => s.Ordinal).SelectMany(s => s.Frames).Take(12).ToList());
        var assets = await Db.MediaAssets.AsNoTracking().Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        return clips.OrderBy(c => c.TrackId).ThenBy(c => c.StartFrame).Select(c =>
        {
            string? title = null, sub = null;
            IReadOnlyList<StoryboardFrame> frames = [];
            if (c.SourceObjectId is { } id)
            {
                if (scenes.TryGetValue(id, out var sc)) { title = sc.Title; sub = sc.SceneNumber is null ? sc.Heading : $"{sc.SceneNumber} · {sc.Heading}"; frames = sceneShots.GetValueOrDefault(id) ?? []; }
                else if (shotsById.TryGetValue(id, out var sh)) { title = $"Shot {sh.Number}"; sub = sh.Description; frames = sh.Frames; }
                else if (assets.TryGetValue(id, out var a)) { title = a.Name; sub = a.Kind.ToString(); }
            }
            return new ClipDto(c.Id, c.TrackId, c.StartFrame, c.DurationFrames, c.SourceInFrame, c.SourceObjectId, c.SourceType, title, sub, c.Label, c.Text,
                c.Intensity, c.TransitionIn, c.IntendedOffsetFrames, c.Muted, c.Placeholder, frames, c.Version);
        }).ToList();
    }
}
