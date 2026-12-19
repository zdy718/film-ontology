using FilmOS.Application.Common;
using FilmOS.Application.Narrative;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;
using FilmOS.Production;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Production;

public sealed record TakeDto(Guid Id, Guid ShotId, string ShotNumber, Guid SceneId, string? SceneNumber, Guid? ShootingDayId, int? DayNumber, string Slate,
    int TakeNumber, string Camera, string? CameraRoll, string? SoundRoll, TimeOnly? RecordedAt, int? DurationSeconds, string Status, string? Notes, int MediaCount, long Version);

public sealed record UpsertTakeRequest(Guid? ShotId, Guid? ShootingDayId, string? Slate, int? TakeNumber, string? Camera, string? CameraRoll, string? SoundRoll,
    TimeOnly? RecordedAt, int? DurationSeconds, TakeStatus? Status, string? Notes, long? ExpectedVersion);

public sealed record ContinuityNoteDto(Guid Id, Guid SceneId, string? SceneNumber, Guid? ShotId, Guid? TakeId, string Category, string Text, string? ImageUrl,
    string? Author, DateTimeOffset CreatedAt, long Version);

public sealed record UpsertContinuityRequest(Guid? SceneId, Guid? ShotId, Guid? TakeId, ContinuityCategory? Category, string? Text, string? ImageUrl, long? ExpectedVersion);

public sealed record DailyReportStrip(Guid WorkId, Guid SceneId, string? SceneNumber, string? Heading, string Pages, int PageEighths, string Status,
    int Takes, int Setups, int Circled);

public sealed record DailyReportDto(Guid ShootingDayId, int DayNumber, DateOnly Date, string Unit, string? ScheduledCall, string? ScheduledWrap,
    Guid? ReportId, TimeOnly? ActualCall, TimeOnly? FirstShot, TimeOnly? LunchStart, TimeOnly? Wrap, string? Weather, string? Notes, string? Incidents,
    string Status, string? SubmittedBy, IReadOnlyList<DailyReportStrip> Strips, string ScheduledPages, string CompletedPages, int ScenesCompleted,
    int ScenesScheduled, int Setups, int Takes, int Circled, int RecordedSeconds, IReadOnlyList<TakeDto> TakeLog, IReadOnlyList<ContinuityNoteDto> Continuity,
    IReadOnlyList<string> Variances, long? Version);

public sealed record UpsertDailyReportRequest(TimeOnly? ActualCall, TimeOnly? FirstShot, TimeOnly? LunchStart, TimeOnly? Wrap, string? Weather, string? Notes,
    string? Incidents, bool? Submit, long? ExpectedVersion);

public sealed record ProgressDay(Guid DayId, int DayNumber, DateOnly Date, int PlannedEighths, int CompletedEighths, int ScenesPlanned, int ScenesCompleted,
    int Takes, int Setups, bool Reported);

public sealed record ProductionProgressDto(Guid ScheduleId, string Schedule, IReadOnlyList<ProgressDay> Days, int TotalEighths, int CompletedEighths,
    int TotalScenes, int CompletedScenes, int TotalTakes, int CircledTakes, string PagesLabel, string CompletedLabel);

/// <summary>Set Operations (spec §12): actual times, takes, continuity and daily reports compared with the plan.</summary>
public sealed class SetService(OntologyWriter w, ProjectAccess access, RelationService relations, RequestContext ctx)
{
    private FilmOsDbContext Db => w.Db;

    // ---------- Takes ----------
    public async Task<IReadOnlyList<TakeDto>> TakesAsync(Guid projectId, Guid? shotId, Guid? sceneId, Guid? dayId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Db.Takes.AsNoTracking().Where(t => t.ProjectId == projectId);
        if (shotId is { } sh) q = q.Where(t => t.ShotId == sh);
        if (sceneId is { } sc) q = q.Where(t => t.SceneId == sc);
        if (dayId is { } d) q = q.Where(t => t.ShootingDayId == d);
        return await TakeDtosAsync(await q.ToListAsync(ct), ct);
    }

    public async Task<TakeDto> CreateTakeAsync(Guid projectId, UpsertTakeRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var shot = await Db.Shots.GetAsync(projectId, req.ShotId ?? throw new DomainValidationException("shot_required", "A take records a planned shot."), "Shot", ct);
        if (req.ShootingDayId is { } dayId) await Db.ShootingDays.AsNoTracking().GetAsync(projectId, dayId, "Shooting day", ct);
        var camera = string.IsNullOrWhiteSpace(req.Camera) ? "A" : req.Camera.Trim().ToUpperInvariant();
        var next = (await Db.Takes.Where(t => t.ShotId == shot.Id && t.Camera == camera).Select(t => (int?)t.TakeNumber).MaxAsync(ct) ?? 0) + 1;
        var number = req.TakeNumber ?? next;
        if (number <= 0) throw new DomainValidationException("invalid_take", "Take numbers start at 1.");
        if (await Db.Takes.AnyAsync(t => t.ShotId == shot.Id && t.Camera == camera && t.TakeNumber == number, ct))
            throw new ConflictException("duplicate_take", $"Take {number} on camera {camera} already exists for this shot.");
        var take = w.Register(new Take
        {
            ProjectId = projectId, ShotId = shot.Id, SceneId = shot.SceneId, ShootingDayId = req.ShootingDayId, Camera = camera,
            Slate = string.IsNullOrWhiteSpace(req.Slate) ? shot.Number : Guard.Required(req.Slate, "slate", 16), TakeNumber = number,
        });
        ApplyTake(take, req);
        if (shot.Status is ShotStatus.Planned or ShotStatus.Approved or ShotStatus.Scheduled) shot.Status = ShotStatus.Shot;
        relations.Stage(projectId, RelationTypes.Captures, take.Id, ObjectType.Take, shot.Id, ObjectType.Shot, RelationStrength.Strict, Origin.User, null);
        w.Audit(projectId, "take.logged", take.Id, ObjectType.Take, new { take.Slate, take.TakeNumber, take.Camera, take.Status });
        w.Emit("TakeLogged", projectId, take.Id, take.Version, new { shotId = shot.Id, status = take.Status.ToString() });
        await w.SaveAsync(ct);
        return (await TakeDtosAsync([take], ct))[0];
    }

    public async Task<TakeDto> UpdateTakeAsync(Guid projectId, Guid id, UpsertTakeRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var take = await Db.Takes.GetAsync(projectId, id, "Take", ct);
        Guard.ExpectVersion("Take", req.ExpectedVersion, take.Version);
        if (req.Slate is not null) take.Slate = Guard.Required(req.Slate, "slate", 16);
        ApplyTake(take, req);
        w.Audit(projectId, "take.updated", id, ObjectType.Take, new { req.Status, req.Notes });
        w.Emit("TakeChanged", projectId, id, take.Version + 1, new { status = take.Status.ToString() });
        await w.SaveAsync(ct);
        return (await TakeDtosAsync([take], ct))[0];
    }

    private static void ApplyTake(Take t, UpsertTakeRequest req)
    {
        if (req.CameraRoll is not null) t.CameraRoll = Guard.Optional(req.CameraRoll, "cameraRoll", 16);
        if (req.SoundRoll is not null) t.SoundRoll = Guard.Optional(req.SoundRoll, "soundRoll", 16);
        if (req.RecordedAt is not null) t.RecordedAt = req.RecordedAt;
        if (req.DurationSeconds is { } d) t.DurationSeconds = d >= 0 ? d : throw new DomainValidationException("invalid_duration", "Duration cannot be negative.");
        if (req.Status is not null) t.Status = req.Status.Value;
        if (req.Notes is not null) t.Notes = Guard.Optional(req.Notes, "notes", 2000);
    }

    // ---------- Continuity ----------
    public async Task<IReadOnlyList<ContinuityNoteDto>> ContinuityAsync(Guid projectId, Guid? sceneId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Db.ContinuityNotes.AsNoTracking().Where(n => n.ProjectId == projectId);
        if (sceneId is { } s) q = q.Where(n => n.SceneId == s);
        return await NoteDtosAsync(await q.OrderByDescending(n => n.CreatedAt).ToListAsync(ct), ct);
    }

    public async Task<ContinuityNoteDto> AddContinuityAsync(Guid projectId, UpsertContinuityRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var sceneId = req.SceneId ?? throw new DomainValidationException("scene_required", "A continuity note belongs to a scene.");
        await Db.Scenes.AsNoTracking().GetAsync(projectId, sceneId, "Scene", ct);
        if (req.ShotId is { } sh) await Db.Shots.AsNoTracking().GetAsync(projectId, sh, "Shot", ct);
        if (req.TakeId is { } tk) await Db.Takes.AsNoTracking().GetAsync(projectId, tk, "Take", ct);
        var n = new ContinuityNote
        {
            ProjectId = projectId, SceneId = sceneId, ShotId = req.ShotId, TakeId = req.TakeId, Category = req.Category ?? ContinuityCategory.Other,
            Text = Guard.Required(req.Text, "text", 4000), ImageUrl = ValidUrl(req.ImageUrl), AuthorId = ctx.RequireUser(),
        };
        Db.ContinuityNotes.Add(n);
        w.Audit(projectId, "continuity.noted", sceneId, ObjectType.Scene, new { n.Category });
        await w.SaveAsync(ct);
        return (await NoteDtosAsync([n], ct))[0];
    }

    public async Task<ContinuityNoteDto> UpdateContinuityAsync(Guid projectId, Guid id, UpsertContinuityRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var n = await Db.ContinuityNotes.GetAsync(projectId, id, "Continuity note", ct);
        Guard.ExpectVersion("Continuity note", req.ExpectedVersion, n.Version);
        if (req.Text is not null) n.Text = Guard.Required(req.Text, "text", 4000);
        if (req.Category is not null) n.Category = req.Category.Value;
        if (req.ImageUrl is not null) n.ImageUrl = ValidUrl(req.ImageUrl);
        w.Audit(projectId, "continuity.updated", n.SceneId, ObjectType.Scene, new { id });
        await w.SaveAsync(ct);
        return (await NoteDtosAsync([n], ct))[0];
    }

    private static string? ValidUrl(string? url) =>
        string.IsNullOrWhiteSpace(url) ? null
        : Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http") ? u.ToString()
        : throw new DomainValidationException("invalid_url", "Images must be http(s) URLs.");

    // ---------- Daily reports ----------
    public async Task<DailyReportDto> DailyReportAsync(Guid projectId, Guid dayId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var day = await Db.ShootingDays.AsNoTracking().GetAsync(projectId, dayId, "Shooting day", ct);
        var report = await Db.DailyReports.AsNoTracking().FirstOrDefaultAsync(r => r.ShootingDayId == dayId, ct);
        var works = await Db.ScheduledWorks.AsNoTracking().Where(x => x.ShootingDayId == dayId).OrderBy(x => x.OrderKey).ToListAsync(ct);
        var sceneIds = works.Select(x => x.SceneId).ToList();
        var scenes = await Db.Scenes.AsNoTracking().Where(s => sceneIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var pages = await ShotService.PageEighthsAsync(Db, projectId, ct);
        var takes = await Db.Takes.AsNoTracking().Where(t => t.ShootingDayId == dayId).ToListAsync(ct);
        var takeDtos = await TakeDtosAsync(takes, ct);
        var strips = works.Select(x =>
        {
            var mine = takes.Where(t => t.SceneId == x.SceneId).ToList();
            var p = pages.GetValueOrDefault(x.SceneId);
            return new DailyReportStrip(x.Id, x.SceneId, scenes.GetValueOrDefault(x.SceneId)?.SceneNumber, scenes.GetValueOrDefault(x.SceneId)?.Heading,
                p == 0 ? "—" : ScriptMetrics.FormatEighths(p), p, x.Status.ToString(), mine.Count, mine.Select(t => t.ShotId).Distinct().Count(), mine.Count(t => t.Status == TakeStatus.Circled));
        }).ToList();
        var scheduledEighths = strips.Sum(s => s.PageEighths);
        var completedEighths = strips.Where(s => s.Status == nameof(WorkStatus.Completed)).Sum(s => s.PageEighths) +
                               strips.Where(s => s.Status == nameof(WorkStatus.Partial)).Sum(s => s.PageEighths / 2);
        var variances = new List<string>();
        if (report?.ActualCall is { } ac && day.CallTime is { } sc)
        {
            var late = SignedMinutesDiff(sc, ac);
            if (late > 0) variances.Add($"Call was {late} min late.");
        }
        if (report?.Wrap is { } wr && day.WrapTime is { } sw)
        {
            var anchor = day.CallTime ?? report.ActualCall;
            var over = anchor is { } call
                ? ElapsedMinutes(call, wr) - ElapsedMinutes(call, sw)
                : SignedMinutesDiff(sw, wr);
            if (over > 0) variances.Add($"Wrapped {over} min over schedule.");
        }
        foreach (var s in strips.Where(s => s.Status is nameof(WorkStatus.NotShot) or nameof(WorkStatus.Partial)))
            variances.Add($"Scene {s.SceneNumber}: {(s.Status == nameof(WorkStatus.NotShot) ? "not shot; needs rescheduling" : "partially shot; remainder needs rescheduling")}.");
        foreach (var s in strips.Where(s => s.Status == nameof(WorkStatus.Scheduled) && s.Takes > 0))
            variances.Add($"Scene {s.SceneNumber}: takes logged but the strip is still marked Scheduled.");
        var unscheduledTakes = takes.Where(t => !sceneIds.Contains(t.SceneId)).Select(t => t.SceneId).Distinct().Count();
        if (unscheduledTakes > 0) variances.Add($"{unscheduledTakes} scene(s) were shot that are not on today's schedule.");
        var notes = await NoteDtosAsync(await Db.ContinuityNotes.AsNoTracking().Where(n => sceneIds.Contains(n.SceneId)).OrderByDescending(n => n.CreatedAt).ToListAsync(ct), ct);
        string? submitter = report?.SubmittedBy is { } sb ? await Db.Users.Where(u => u.Id == sb).Select(u => u.DisplayName).FirstOrDefaultAsync(ct) : null;
        return new DailyReportDto(day.Id, day.DayNumber, day.Date, day.Unit, day.CallTime?.ToString("HH:mm"), day.WrapTime?.ToString("HH:mm"), report?.Id,
            report?.ActualCall, report?.FirstShot, report?.LunchStart, report?.Wrap, report?.Weather, report?.Notes, report?.Incidents,
            report?.Status.ToString() ?? "NotStarted", submitter, strips, ScriptMetrics.FormatEighths(scheduledEighths), ScriptMetrics.FormatEighths(completedEighths),
            strips.Count(s => s.Status == nameof(WorkStatus.Completed)), strips.Count, takes.Select(t => t.ShotId).Distinct().Count(), takes.Count,
            takes.Count(t => t.Status == TakeStatus.Circled), takes.Sum(t => t.DurationSeconds ?? 0), takeDtos, notes, variances, report?.Version);
    }

    public async Task<DailyReportDto> SaveDailyReportAsync(Guid projectId, Guid dayId, UpsertDailyReportRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await Db.ShootingDays.AsNoTracking().GetAsync(projectId, dayId, "Shooting day", ct);
        var r = await Db.DailyReports.FirstOrDefaultAsync(x => x.ShootingDayId == dayId, ct);
        if (r is null) { r = new DailyReport { ProjectId = projectId, ShootingDayId = dayId }; Db.DailyReports.Add(r); }
        else Guard.ExpectVersion("Daily report", req.ExpectedVersion, r.Version);
        if (r.Status == DailyReportStatus.Submitted) throw new ConflictException("report_submitted", "This daily report was submitted and is now a record.");
        if (req.ActualCall is not null) r.ActualCall = req.ActualCall;
        if (req.FirstShot is not null) r.FirstShot = req.FirstShot;
        if (req.LunchStart is not null) r.LunchStart = req.LunchStart;
        if (req.Wrap is not null) r.Wrap = req.Wrap;
        if (req.Weather is not null) r.Weather = Guard.Optional(req.Weather, "weather", 200);
        if (req.Notes is not null) r.Notes = Guard.Optional(req.Notes, "notes", 8000);
        if (req.Incidents is not null) r.Incidents = Guard.Optional(req.Incidents, "incidents", 8000);
        if (req.Submit == true)
        {
            r.Status = DailyReportStatus.Submitted;
            r.SubmittedBy = ctx.RequireUser();
            w.Emit("DailyReportSubmitted", projectId, r.Id, r.Version, new { dayId });
        }
        w.Audit(projectId, req.Submit == true ? "daily_report.submitted" : "daily_report.saved", null, null, new { dayId });
        await w.SaveAsync(ct);
        return await DailyReportAsync(projectId, dayId, ct);
    }

    public async Task<ProductionProgressDto> ProgressAsync(Guid projectId, Guid scheduleId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var s = await Db.ScheduleVersions.AsNoTracking().GetAsync(projectId, scheduleId, "Schedule", ct);
        var days = await Db.ShootingDays.AsNoTracking().Where(d => d.ScheduleVersionId == scheduleId).OrderBy(d => d.Date).ToListAsync(ct);
        var works = await Db.ScheduledWorks.AsNoTracking().Where(x => x.ScheduleVersionId == scheduleId).ToListAsync(ct);
        var dayIds = days.Select(d => d.Id).ToList();
        var takes = await Db.Takes.AsNoTracking().Where(t => t.ShootingDayId != null && dayIds.Contains(t.ShootingDayId!.Value)).ToListAsync(ct);
        var reported = await Db.DailyReports.AsNoTracking().Where(r => dayIds.Contains(r.ShootingDayId)).Select(r => r.ShootingDayId).ToListAsync(ct);
        var pages = await ShotService.PageEighthsAsync(Db, projectId, ct);
        int Eighths(ScheduledWork x) => x.Status == WorkStatus.Completed ? pages.GetValueOrDefault(x.SceneId) : x.Status == WorkStatus.Partial ? pages.GetValueOrDefault(x.SceneId) / 2 : 0;
        var list = days.Select(d =>
        {
            var mine = works.Where(x => x.ShootingDayId == d.Id).ToList();
            var dt = takes.Where(t => t.ShootingDayId == d.Id).ToList();
            return new ProgressDay(d.Id, d.DayNumber, d.Date, mine.Sum(x => pages.GetValueOrDefault(x.SceneId)), mine.Sum(Eighths), mine.Count,
                mine.Count(x => x.Status == WorkStatus.Completed), dt.Count, dt.Select(t => t.ShotId).Distinct().Count(), reported.Contains(d.Id));
        }).ToList();
        var total = list.Sum(d => d.PlannedEighths);
        var done = list.Sum(d => d.CompletedEighths);
        return new ProductionProgressDto(scheduleId, s.Label, list, total, done, works.Select(x => x.SceneId).Distinct().Count(),
            works.Where(x => x.Status == WorkStatus.Completed).Select(x => x.SceneId).Distinct().Count(), takes.Count, takes.Count(t => t.Status == TakeStatus.Circled),
            ScriptMetrics.FormatEighths(total), ScriptMetrics.FormatEighths(done));
    }

    public async Task<string> TakesCsvAsync(Guid projectId, Guid? dayId, CancellationToken ct)
    {
        var takes = await TakesAsync(projectId, null, null, dayId, ct);
        var rows = new List<IEnumerable<object?>>
        {
            new object?[] { "Scene", "Shot", "Slate", "Take", "Camera", "Day", "Status", "Duration (s)", "Camera Roll", "Sound Roll", "Recorded At", "Notes" },
        };
        rows.AddRange(takes.Select(t => new object?[]
        {
            t.SceneNumber, t.ShotNumber, t.Slate, t.TakeNumber, t.Camera, t.DayNumber, t.Status, t.DurationSeconds,
            t.CameraRoll, t.SoundRoll, t.RecordedAt?.ToString("HH:mm"), t.Notes,
        }));
        return ProjectQuery.Csv(rows);
    }

    public async Task<string> DailyReportCsvAsync(Guid projectId, Guid dayId, CancellationToken ct)
    {
        var dpr = await DailyReportAsync(projectId, dayId, ct);
        var rows = new List<IEnumerable<object?>>
        {
            new object?[] { "Day", dpr.DayNumber, "Date", dpr.Date.ToString("yyyy-MM-dd"), "Unit", dpr.Unit, "Status", dpr.Status },
            new object?[] { "Scheduled Call", dpr.ScheduledCall, "Actual Call", dpr.ActualCall?.ToString("HH:mm"), "First Shot", dpr.FirstShot?.ToString("HH:mm"), "Lunch", dpr.LunchStart?.ToString("HH:mm"), "Scheduled Wrap", dpr.ScheduledWrap, "Actual Wrap", dpr.Wrap?.ToString("HH:mm") },
            new object?[] { "Scheduled Pages", dpr.ScheduledPages, "Completed Pages", dpr.CompletedPages, "Setups", dpr.Setups, "Takes", dpr.Takes, "Circled", dpr.Circled, "Recorded (s)", dpr.RecordedSeconds },
            Array.Empty<object?>(),
            new object?[] { "Scene", "Heading", "Pages", "Status", "Setups", "Takes", "Circled" },
        };
        rows.AddRange(dpr.Strips.Select(s => new object?[] { s.SceneNumber, s.Heading, s.Pages, s.Status, s.Setups, s.Takes, s.Circled }));
        if (dpr.Variances.Count > 0)
        {
            rows.Add([]);
            rows.Add(new object?[] { "Variances" });
            rows.AddRange(dpr.Variances.Select(v => new object?[] { v }));
        }
        return ProjectQuery.Csv(rows);
    }

    /// <summary>Elapsed minutes from start to end, rolling across midnight when end &lt; start (overnight shoots).</summary>
    internal static int ElapsedMinutes(TimeOnly start, TimeOnly end) =>
        end >= start ? (int)(end - start).TotalMinutes : (int)(TimeSpan.FromHours(24) - (start - end)).TotalMinutes;

    /// <summary>Signed difference (actual - scheduled) in [-720, +720] minutes so midnight rollovers stay positive.</summary>
    internal static int SignedMinutesDiff(TimeOnly scheduled, TimeOnly actual)
    {
        var raw = (int)(actual - scheduled).TotalMinutes;
        if (raw < -720) raw += 1440;
        else if (raw > 720) raw -= 1440;
        return raw;
    }

    // ---------- helpers ----------
    internal async Task<IReadOnlyList<TakeDto>> TakeDtosAsync(IReadOnlyList<Take> takes, CancellationToken ct)
    {
        var shotIds = takes.Select(t => t.ShotId).Distinct().ToList();
        var shots = await Db.Shots.AsNoTracking().Where(s => shotIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Number, ct);
        var sceneIds = takes.Select(t => t.SceneId).Distinct().ToList();
        var scenes = await Db.Scenes.AsNoTracking().Where(s => sceneIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.SceneNumber, ct);
        var dayIds = takes.Where(t => t.ShootingDayId != null).Select(t => t.ShootingDayId!.Value).Distinct().ToList();
        var days = await Db.ShootingDays.AsNoTracking().Where(d => dayIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.DayNumber, ct);
        var ids = takes.Select(t => t.Id).ToList();
        var media = await Db.MediaAssets.AsNoTracking().Where(m => m.TakeId != null && ids.Contains(m.TakeId!.Value)).GroupBy(m => m.TakeId!.Value)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.N, ct);
        return takes.OrderBy(t => ShotService.SortKey(scenes.GetValueOrDefault(t.SceneId))).ThenBy(t => shots.GetValueOrDefault(t.ShotId)).ThenBy(t => t.Camera).ThenBy(t => t.TakeNumber)
            .Select(t => new TakeDto(t.Id, t.ShotId, shots.GetValueOrDefault(t.ShotId, "?"), t.SceneId, scenes.GetValueOrDefault(t.SceneId), t.ShootingDayId,
                t.ShootingDayId is { } d ? days.GetValueOrDefault(d) : null, t.Slate, t.TakeNumber, t.Camera, t.CameraRoll, t.SoundRoll, t.RecordedAt, t.DurationSeconds,
                t.Status.ToString(), t.Notes, media.GetValueOrDefault(t.Id), t.Version)).ToList();
    }

    private async Task<IReadOnlyList<ContinuityNoteDto>> NoteDtosAsync(IReadOnlyList<ContinuityNote> notes, CancellationToken ct)
    {
        var sceneIds = notes.Select(n => n.SceneId).Distinct().ToList();
        var scenes = await Db.Scenes.AsNoTracking().Where(s => sceneIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.SceneNumber, ct);
        var authorIds = notes.Where(n => n.AuthorId != null).Select(n => n.AuthorId!.Value).Distinct().ToList();
        var authors = await Db.Users.AsNoTracking().Where(u => authorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        return notes.Select(n => new ContinuityNoteDto(n.Id, n.SceneId, scenes.GetValueOrDefault(n.SceneId), n.ShotId, n.TakeId, n.Category.ToString(), n.Text,
            n.ImageUrl, n.AuthorId is { } a ? authors.GetValueOrDefault(a) : null, n.CreatedAt, n.Version)).ToList();
    }
}
