using System.Text.Json;
using FilmOS.Application.Common;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Ordering;
using FilmOS.Production;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Production;

public sealed record ScheduleSummaryDto(Guid Id, string Label, string State, Guid? ParentId, string? Notes, int WorkdayMinutes, int DayCount,
    DateOnly? FirstDate, DateOnly? LastDate, int ScheduledScenes, int TotalScenes, long Version, DateTimeOffset UpdatedAt);

public sealed record CreateScheduleRequest(string Label, string? Notes, int? WorkdayMinutes, DateOnly? StartDate, int? Days, bool? SkipWeekends);

public sealed record UpdateScheduleRequest(string? Label, string? Notes, int? WorkdayMinutes, ScheduleState? State, long? ExpectedVersion);

public sealed record BranchScheduleRequest(string Label);

public sealed record UpsertDayRequest(DateOnly? Date, string? Unit, TimeOnly? CallTime, TimeOnly? WrapTime, string? Notes, string? Sunrise, string? Sunset,
    string? WeatherForecast, long? ExpectedVersion);

public sealed record AddWorkRequest(Guid SceneId, Guid ShootingDayId, Guid? AfterWorkId, int? EstimatedMinutes, Guid? LocationResourceId, string? Note);

public sealed record MoveWorkRequest(Guid ShootingDayId, Guid? AfterWorkId, long? ExpectedVersion);

public sealed record UpdateWorkRequest(int? EstimatedMinutes, Guid? LocationResourceId, WorkStatus? Status, string? Note, bool ClearLocation = false, long? ExpectedVersion = null);

public sealed record StripDto(Guid WorkId, Guid SceneId, string? SceneNumber, string Title, string? Heading, string? Setting, string? TimeOfDay, string? StoryLocation,
    int PageEighths, string Pages, int? EstimatedMinutes, IReadOnlyList<int> Cast, Guid? LocationResourceId, string? Location, string Status, string? Note, bool SceneRetired, long Version);

public sealed record UnscheduledSceneDto(Guid SceneId, string? SceneNumber, string Title, string? Heading, string? Setting, string? TimeOfDay, int PageEighths, string Pages, IReadOnlyList<int> Cast);

public sealed record DayDto(Guid Id, int DayNumber, DateOnly Date, string Unit, TimeOnly? CallTime, TimeOnly? WrapTime, string? Notes, string? Sunrise, string? Sunset,
    string? WeatherForecast, IReadOnlyList<StripDto> Strips, int PageEighths, string Pages, int EstimatedMinutes, int WindowMinutes, int Locations, bool HasReport,
    int LatestCallSheet, long Version);

public sealed record CastIndexEntry(int Number, Guid CharacterId, string Character, Guid? ResourceId, string? Performer, int Scenes);

public sealed record ScheduleIssue(string Severity, string Code, string Message, Guid? DayId, Guid? WorkId, Guid? SceneId, Guid? ResourceId);

public sealed record StripboardDto(ScheduleSummaryDto Schedule, IReadOnlyList<DayDto> Days, IReadOnlyList<UnscheduledSceneDto> Unscheduled,
    IReadOnlyList<CastIndexEntry> Cast, IReadOnlyList<ScheduleIssue> Issues);

public sealed record CallSheetScene(string? SceneNumber, string Heading, string? Synopsis, string Pages, IReadOnlyList<int> Cast, string? Location, string? Address, string? TimeOfDay);

public sealed record CallSheetCast(int Number, string Character, string? Performer, string Call);

public sealed record CallSheetCrew(string Department, string? Role, string Name, string Call);

public sealed record CallSheetDto(Guid DayId, string Project, string Schedule, int DayNumber, int TotalDays, DateOnly Date, string Unit, string? CallTime, string? WrapTime,
    string? Sunrise, string? Sunset, string? Weather, string? Notes, IReadOnlyList<CallSheetScene> Scenes, IReadOnlyList<CallSheetCast> Cast,
    IReadOnlyList<CallSheetCrew> Crew, IReadOnlyDictionary<string, IReadOnlyList<string>> Requirements, IReadOnlyList<string> Locations,
    IReadOnlyList<CallSheetScene> Advance, string TotalPages, IReadOnlyList<string> Warnings);

public sealed record CallSheetRevisionDto(Guid Id, Guid ShootingDayId, int RevisionNumber, string Status, DateTimeOffset? IssuedAt, string? IssuedBy, string? Notes, CallSheetDto Sheet);

public sealed record IssueCallSheetRequest(string? Notes);

/// <summary>
/// Production Planner, part 2 (spec §11, §20 MVP): manual stripboard scheduling with deterministic validation.
/// Generated schedules are out of scope until duration and availability data are reliable.
/// </summary>
public sealed class ScheduleService(OntologyWriter w, ProjectAccess access, PlanningService planning, RequestContext ctx)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private FilmOsDbContext Db => w.Db;

    public async Task<IReadOnlyList<ScheduleSummaryDto>> ListAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var list = await Db.ScheduleVersions.AsNoTracking().Where(s => s.ProjectId == projectId).OrderBy(s => s.CreatedAt).ToListAsync(ct);
        var result = new List<ScheduleSummaryDto>();
        foreach (var s in list) result.Add(await SummaryAsync(s, ct));
        return result;
    }

    public async Task<StripboardDto> CreateAsync(Guid projectId, CreateScheduleRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var s = new ScheduleVersion { ProjectId = projectId, Label = Guard.Required(req.Label, "label", 200), Notes = Guard.Optional(req.Notes, "notes", 4000), WorkdayMinutes = req.WorkdayMinutes is > 0 ? req.WorkdayMinutes.Value : 720 };
        Db.ScheduleVersions.Add(s);
        if (req.StartDate is { } start && req.Days is > 0)
        {
            var date = start;
            for (var n = 1; n <= Math.Min(req.Days.Value, 200); n++)
            {
                while (req.SkipWeekends == true && date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) date = date.AddDays(1);
                Db.ShootingDays.Add(new ShootingDay { ProjectId = projectId, ScheduleVersionId = s.Id, DayNumber = n, Date = date, CallTime = new TimeOnly(7, 0), WrapTime = new TimeOnly(19, 0) });
                date = date.AddDays(1);
            }
        }
        w.Audit(projectId, "schedule.created", null, null, new { scheduleId = s.Id, s.Label });
        w.Emit("ScheduleVersionCreated", projectId, s.Id, s.Version);
        await w.SaveAsync(ct);
        return await BoardAsync(projectId, s.Id, ct);
    }

    public async Task<StripboardDto> UpdateAsync(Guid projectId, Guid id, UpdateScheduleRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var s = await Db.ScheduleVersions.GetAsync(projectId, id, "Schedule", ct);
        Guard.ExpectVersion("Schedule", req.ExpectedVersion, s.Version);
        if (req.Label is not null) s.Label = Guard.Required(req.Label, "label", 200);
        if (req.Notes is not null) s.Notes = Guard.Optional(req.Notes, "notes", 4000);
        if (req.WorkdayMinutes is { } m) s.WorkdayMinutes = m > 0 ? m : throw new DomainValidationException("invalid_workday", "The working window must be positive.");
        if (req.State is { } st && st != s.State)
        {
            s.State = st;
            w.Emit(st == ScheduleState.Locked ? "ScheduleBaselineLocked" : "ScheduleStateChanged", projectId, id, s.Version + 1, new { state = st.ToString() });
        }
        w.Audit(projectId, "schedule.updated", null, null, new { scheduleId = id, req.Label, req.State, req.WorkdayMinutes });
        await w.SaveAsync(ct);
        return await BoardAsync(projectId, id, ct);
    }

    /// <summary>Copies days and scheduled work into a new draft so alternatives never disturb the baseline.</summary>
    public async Task<StripboardDto> BranchAsync(Guid projectId, Guid id, BranchScheduleRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var src = await Db.ScheduleVersions.AsNoTracking().GetAsync(projectId, id, "Schedule", ct);
        var copy = new ScheduleVersion { ProjectId = projectId, Label = Guard.Required(req.Label, "label", 200), ParentId = id, Notes = src.Notes, WorkdayMinutes = src.WorkdayMinutes };
        Db.ScheduleVersions.Add(copy);
        var dayMap = new Dictionary<Guid, Guid>();
        foreach (var d in await Db.ShootingDays.AsNoTracking().Where(d => d.ScheduleVersionId == id).ToListAsync(ct))
        {
            var nd = new ShootingDay { ProjectId = projectId, ScheduleVersionId = copy.Id, DayNumber = d.DayNumber, Date = d.Date, Unit = d.Unit, CallTime = d.CallTime, WrapTime = d.WrapTime, Notes = d.Notes, Sunrise = d.Sunrise, Sunset = d.Sunset, WeatherForecast = d.WeatherForecast };
            dayMap[d.Id] = nd.Id;
            Db.ShootingDays.Add(nd);
        }
        foreach (var x in await Db.ScheduledWorks.AsNoTracking().Where(x => x.ScheduleVersionId == id).ToListAsync(ct))
            Db.ScheduledWorks.Add(new ScheduledWork { ProjectId = projectId, ScheduleVersionId = copy.Id, ShootingDayId = dayMap[x.ShootingDayId], SceneId = x.SceneId, OrderKey = x.OrderKey, EstimatedMinutes = x.EstimatedMinutes, LocationResourceId = x.LocationResourceId, Note = x.Note });
        w.Audit(projectId, "schedule.branched", null, null, new { from = id, to = copy.Id });
        await w.SaveAsync(ct);
        return await BoardAsync(projectId, copy.Id, ct);
    }

    // ---------- Days ----------
    public async Task<StripboardDto> AddDayAsync(Guid projectId, Guid scheduleId, UpsertDayRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var s = await EditableAsync(projectId, scheduleId, ct);
        var days = await Db.ShootingDays.Where(d => d.ScheduleVersionId == scheduleId).ToListAsync(ct);
        var date = req.Date ?? (days.Count == 0 ? DateOnly.FromDateTime(w.Now.UtcDateTime) : days.Max(d => d.Date).AddDays(1));
        var day = new ShootingDay { ProjectId = projectId, ScheduleVersionId = s.Id, Date = date, CallTime = new TimeOnly(7, 0), WrapTime = new TimeOnly(19, 0) };
        ApplyDay(day, req);
        Db.ShootingDays.Add(day);
        Renumber(days.Append(day));
        w.Audit(projectId, "schedule.day_added", null, null, new { scheduleId, date });
        await w.SaveAsync(ct);
        return await BoardAsync(projectId, scheduleId, ct);
    }

    public async Task<StripboardDto> UpdateDayAsync(Guid projectId, Guid scheduleId, Guid dayId, UpsertDayRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await EditableAsync(projectId, scheduleId, ct);
        var days = await Db.ShootingDays.Where(d => d.ScheduleVersionId == scheduleId).ToListAsync(ct);
        var day = days.FirstOrDefault(d => d.Id == dayId) ?? throw new NotFoundException("Shooting day", dayId);
        Guard.ExpectVersion("Shooting day", req.ExpectedVersion, day.Version);
        ApplyDay(day, req);
        Renumber(days);
        w.Audit(projectId, "schedule.day_updated", null, null, new { scheduleId, dayId, req.Date });
        w.Emit("ShootingDayChanged", projectId, dayId, day.Version + 1);
        await w.SaveAsync(ct);
        return await BoardAsync(projectId, scheduleId, ct);
    }

    public async Task<StripboardDto> DeleteDayAsync(Guid projectId, Guid scheduleId, Guid dayId, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await EditableAsync(projectId, scheduleId, ct);
        var days = await Db.ShootingDays.Where(d => d.ScheduleVersionId == scheduleId).ToListAsync(ct);
        var day = days.FirstOrDefault(d => d.Id == dayId) ?? throw new NotFoundException("Shooting day", dayId);
        if (await Db.DailyReports.AnyAsync(r => r.ShootingDayId == dayId, ct) || await Db.Takes.AnyAsync(t => t.ShootingDayId == dayId, ct))
            throw new ConflictException("day_has_records", "This day has set records (takes or a daily report) and cannot be removed.");
        Db.ShootingDays.Remove(day); // scheduled work cascades back to "unscheduled"
        days.Remove(day);
        Renumber(days);
        w.Audit(projectId, "schedule.day_removed", null, null, new { scheduleId, dayId });
        await w.SaveAsync(ct);
        return await BoardAsync(projectId, scheduleId, ct);
    }

    private static void ApplyDay(ShootingDay d, UpsertDayRequest req)
    {
        if (req.Date is { } date) d.Date = date;
        if (req.Unit is not null) d.Unit = Guard.Required(req.Unit, "unit", 48);
        if (req.CallTime is not null) d.CallTime = req.CallTime;
        if (req.WrapTime is not null) d.WrapTime = req.WrapTime;
        if (req.Notes is not null) d.Notes = Guard.Optional(req.Notes, "notes", 4000);
        if (req.Sunrise is not null) d.Sunrise = Guard.Optional(req.Sunrise, "sunrise", 16);
        if (req.Sunset is not null) d.Sunset = Guard.Optional(req.Sunset, "sunset", 16);
        if (req.WeatherForecast is not null) d.WeatherForecast = Guard.Optional(req.WeatherForecast, "weatherForecast", 200);
    }

    private static void Renumber(IEnumerable<ShootingDay> days)
    {
        var n = 1;
        foreach (var d in days.OrderBy(d => d.Date).ThenBy(d => d.Unit).ThenBy(d => d.CreatedAt)) d.DayNumber = n++;
    }

    // ---------- Scheduled work ----------
    public async Task<StripboardDto> AddWorkAsync(Guid projectId, Guid scheduleId, AddWorkRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await EditableAsync(projectId, scheduleId, ct);
        await Db.Scenes.AsNoTracking().GetAsync(projectId, req.SceneId, "Scene", ct);
        var day = await Db.ShootingDays.FirstOrDefaultAsync(d => d.ScheduleVersionId == scheduleId && d.Id == req.ShootingDayId, ct) ?? throw new NotFoundException("Shooting day", req.ShootingDayId);
        if (req.LocationResourceId is { } loc) await LocationAsync(projectId, loc, ct);
        var work = new ScheduledWork
        {
            ProjectId = projectId, ScheduleVersionId = scheduleId, ShootingDayId = day.Id, SceneId = req.SceneId,
            OrderKey = await KeyAfterAsync(day.Id, req.AfterWorkId, null, ct), EstimatedMinutes = req.EstimatedMinutes,
            LocationResourceId = req.LocationResourceId, Note = Guard.Optional(req.Note, "note", 1000),
        };
        Db.ScheduledWorks.Add(work);
        w.Audit(projectId, "schedule.work_added", req.SceneId, ObjectType.Scene, new { scheduleId, dayId = day.Id });
        w.Emit("ScheduleChanged", projectId, scheduleId, null, new { change = "work_added", sceneId = req.SceneId });
        await w.SaveAsync(ct);
        return await BoardAsync(projectId, scheduleId, ct);
    }

    public async Task<StripboardDto> MoveWorkAsync(Guid projectId, Guid scheduleId, Guid workId, MoveWorkRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await EditableAsync(projectId, scheduleId, ct);
        var work = await Db.ScheduledWorks.FirstOrDefaultAsync(x => x.ScheduleVersionId == scheduleId && x.Id == workId, ct) ?? throw new NotFoundException("Scheduled work", workId);
        Guard.ExpectVersion("Scheduled work", req.ExpectedVersion, work.Version);
        var day = await Db.ShootingDays.FirstOrDefaultAsync(d => d.ScheduleVersionId == scheduleId && d.Id == req.ShootingDayId, ct) ?? throw new NotFoundException("Shooting day", req.ShootingDayId);
        if (req.AfterWorkId == workId) throw new DomainValidationException("invalid_move", "A strip cannot be placed after itself.");
        work.OrderKey = await KeyAfterAsync(day.Id, req.AfterWorkId, workId, ct);
        work.ShootingDayId = day.Id;
        w.Audit(projectId, "schedule.work_moved", work.SceneId, ObjectType.Scene, new { scheduleId, dayId = day.Id, req.AfterWorkId });
        w.Emit("ScheduleChanged", projectId, scheduleId, null, new { change = "work_moved", sceneId = work.SceneId });
        await w.SaveAsync(ct);
        return await BoardAsync(projectId, scheduleId, ct);
    }

    /// <summary>Status updates are allowed on a locked baseline: they record reality (set operations), not plan changes.</summary>
    public async Task<StripboardDto> UpdateWorkAsync(Guid projectId, Guid scheduleId, Guid workId, UpdateWorkRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var s = await Db.ScheduleVersions.AsNoTracking().GetAsync(projectId, scheduleId, "Schedule", ct);
        var work = await Db.ScheduledWorks.FirstOrDefaultAsync(x => x.ScheduleVersionId == scheduleId && x.Id == workId, ct) ?? throw new NotFoundException("Scheduled work", workId);
        Guard.ExpectVersion("Scheduled work", req.ExpectedVersion, work.Version);
        var planChange = req.EstimatedMinutes is not null || req.LocationResourceId is not null || req.ClearLocation;
        if (planChange && s.State != ScheduleState.Draft) throw new ConflictException("schedule_locked", "This schedule is locked. Branch it to change the plan.");
        if (req.EstimatedMinutes is { } m) work.EstimatedMinutes = m >= 0 ? m : throw new DomainValidationException("invalid_minutes", "Minutes cannot be negative.");
        if (req.ClearLocation) work.LocationResourceId = null;
        else if (req.LocationResourceId is { } loc) { await LocationAsync(projectId, loc, ct); work.LocationResourceId = loc; }
        if (req.Status is not null) work.Status = req.Status.Value;
        if (req.Note is not null) work.Note = Guard.Optional(req.Note, "note", 1000);
        w.Audit(projectId, "schedule.work_updated", work.SceneId, ObjectType.Scene, new { scheduleId, workId, req.Status, req.EstimatedMinutes });
        w.Emit(req.Status is not null ? "ScheduledWorkStatusChanged" : "ScheduleChanged", projectId, scheduleId, null, new { sceneId = work.SceneId, status = work.Status.ToString() });
        await w.SaveAsync(ct);
        return await BoardAsync(projectId, scheduleId, ct);
    }

    public async Task<StripboardDto> RemoveWorkAsync(Guid projectId, Guid scheduleId, Guid workId, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        await EditableAsync(projectId, scheduleId, ct);
        var work = await Db.ScheduledWorks.FirstOrDefaultAsync(x => x.ScheduleVersionId == scheduleId && x.Id == workId, ct) ?? throw new NotFoundException("Scheduled work", workId);
        Db.ScheduledWorks.Remove(work);
        w.Audit(projectId, "schedule.work_removed", work.SceneId, ObjectType.Scene, new { scheduleId });
        await w.SaveAsync(ct);
        return await BoardAsync(projectId, scheduleId, ct);
    }

    // ---------- Stripboard read model ----------
    public async Task<StripboardDto> BoardAsync(Guid projectId, Guid scheduleId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var s = await Db.ScheduleVersions.AsNoTracking().GetAsync(projectId, scheduleId, "Schedule", ct);
        var ctxData = await LoadAsync(projectId, scheduleId, ct);
        var days = ctxData.Days.OrderBy(d => d.Date).ThenBy(d => d.DayNumber).ToList();
        var reports = await Db.DailyReports.AsNoTracking().Where(r => days.Select(d => d.Id).Contains(r.ShootingDayId)).Select(r => r.ShootingDayId).ToListAsync(ct);
        var sheets = await Db.CallSheets.AsNoTracking().Where(c => days.Select(d => d.Id).Contains(c.ShootingDayId)).GroupBy(c => c.ShootingDayId)
            .Select(g => new { g.Key, N = g.Max(c => c.RevisionNumber) }).ToDictionaryAsync(g => g.Key, g => g.N, ct);

        StripDto Strip(ScheduledWork x)
        {
            var sc = ctxData.Scenes.GetValueOrDefault(x.SceneId);
            var p = ctxData.Pages.GetValueOrDefault(x.SceneId);
            return new StripDto(x.Id, x.SceneId, sc?.SceneNumber, sc?.Title ?? "(missing scene)", sc?.Heading, sc?.Setting, sc?.TimeOfDay, sc?.LocationName, p,
                p == 0 ? "—" : ScriptMetrics.FormatEighths(p), x.EstimatedMinutes, ctxData.CastNumbersFor(x.SceneId), x.LocationResourceId,
                x.LocationResourceId is { } l ? ctxData.Resources.GetValueOrDefault(l)?.Name : null, x.Status.ToString(), x.Note, sc?.Status == SceneStatus.Retired, x.Version);
        }

        var dayDtos = days.Select(d =>
        {
            var strips = ctxData.Works.Where(x => x.ShootingDayId == d.Id).OrderBy(x => x.OrderKey, StringComparer.Ordinal).Select(Strip).ToList();
            var eighths = strips.Sum(x => x.PageEighths);
            return new DayDto(d.Id, d.DayNumber, d.Date, d.Unit, d.CallTime, d.WrapTime, d.Notes, d.Sunrise, d.Sunset, d.WeatherForecast, strips, eighths,
                ScriptMetrics.FormatEighths(eighths), strips.Sum(x => x.EstimatedMinutes ?? 0), Window(s, d),
                strips.Where(x => x.LocationResourceId is not null).Select(x => x.LocationResourceId).Distinct().Count(),
                reports.Contains(d.Id), sheets.GetValueOrDefault(d.Id), d.Version);
        }).ToList();

        var scheduledIds = ctxData.Works.Select(x => x.SceneId).ToHashSet();
        var unscheduled = ctxData.Scenes.Values.Where(sc => sc.Status is SceneStatus.Draft or SceneStatus.Approved && !scheduledIds.Contains(sc.Id))
            .OrderBy(sc => ShotService.SortKey(sc.SceneNumber))
            .Select(sc =>
            {
                var p = ctxData.Pages.GetValueOrDefault(sc.Id);
                return new UnscheduledSceneDto(sc.Id, sc.SceneNumber, sc.Title, sc.Heading, sc.Setting, sc.TimeOfDay, p, p == 0 ? "—" : ScriptMetrics.FormatEighths(p), ctxData.CastNumbersFor(sc.Id));
            }).ToList();

        return new StripboardDto(await SummaryAsync(s, ct), dayDtos, unscheduled, ctxData.Cast, Validate(s, ctxData));
    }

    // ---------- Call sheets ----------
    public async Task<CallSheetDto> CallSheetPreviewAsync(Guid projectId, Guid dayId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var day = await Db.ShootingDays.AsNoTracking().GetAsync(projectId, dayId, "Shooting day", ct);
        return await BuildCallSheetAsync(projectId, day, ct);
    }

    public async Task<IReadOnlyList<CallSheetRevisionDto>> CallSheetRevisionsAsync(Guid projectId, Guid dayId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var rows = await (from c in Db.CallSheets.AsNoTracking()
                          where c.ProjectId == projectId && c.ShootingDayId == dayId
                          join u in Db.Users on c.IssuedBy equals u.Id into uj
                          from u in uj.DefaultIfEmpty()
                          orderby c.RevisionNumber descending
                          select new { c, Name = (string?)u.DisplayName }).ToListAsync(ct);
        return rows.Select(r => new CallSheetRevisionDto(r.c.Id, r.c.ShootingDayId, r.c.RevisionNumber, r.c.Status.ToString(), r.c.IssuedAt, r.Name, r.c.Notes,
            JsonSerializer.Deserialize<CallSheetDto>(r.c.Snapshot, Json)!)).ToList();
    }

    /// <summary>Issues an immutable, revisioned call sheet. Department notifications are a human decision (spec §11).</summary>
    public async Task<CallSheetRevisionDto> IssueCallSheetAsync(Guid projectId, Guid dayId, IssueCallSheetRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var day = await Db.ShootingDays.AsNoTracking().GetAsync(projectId, dayId, "Shooting day", ct);
        var sheet = await BuildCallSheetAsync(projectId, day, ct);
        var previous = await Db.CallSheets.Where(c => c.ShootingDayId == dayId).ToListAsync(ct);
        foreach (var p in previous.Where(p => p.Status == CallSheetStatus.Issued)) p.Status = CallSheetStatus.Superseded;
        var rev = new CallSheetRevision
        {
            ProjectId = projectId, ShootingDayId = dayId, RevisionNumber = previous.Count == 0 ? 1 : previous.Max(p => p.RevisionNumber) + 1,
            Status = CallSheetStatus.Issued, IssuedAt = w.Now, IssuedBy = ctx.RequireUser(), Notes = Guard.Optional(req.Notes, "notes", 2000),
            Snapshot = JsonSerializer.Serialize(sheet, Json),
        };
        Db.CallSheets.Add(rev);
        w.Audit(projectId, "callsheet.issued", null, null, new { dayId, rev.RevisionNumber });
        w.Emit("CallSheetIssued", projectId, rev.Id, rev.Version, new { dayId, revision = rev.RevisionNumber });
        await w.SaveAsync(ct);
        return (await CallSheetRevisionsAsync(projectId, dayId, ct)).First(r => r.Id == rev.Id);
    }

    private async Task<CallSheetDto> BuildCallSheetAsync(Guid projectId, ShootingDay day, CancellationToken ct)
    {
        var s = await Db.ScheduleVersions.AsNoTracking().FirstAsync(x => x.Id == day.ScheduleVersionId, ct);
        var project = await Db.Projects.AsNoTracking().FirstAsync(p => p.Id == projectId, ct);
        var data = await LoadAsync(projectId, s.Id, ct);
        var ordered = data.Days.OrderBy(d => d.Date).ThenBy(d => d.DayNumber).ToList();
        var works = data.Works.Where(x => x.ShootingDayId == day.Id).OrderBy(x => x.OrderKey, StringComparer.Ordinal).ToList();
        CallSheetScene SceneLine(ScheduledWork x)
        {
            var sc = data.Scenes.GetValueOrDefault(x.SceneId);
            var loc = x.LocationResourceId is { } l ? data.Resources.GetValueOrDefault(l) : null;
            var p = data.Pages.GetValueOrDefault(x.SceneId);
            return new CallSheetScene(sc?.SceneNumber, sc?.Heading ?? "(missing scene)", sc?.Summary, p == 0 ? "—" : ScriptMetrics.FormatEighths(p),
                data.CastNumbersFor(x.SceneId), loc?.Name ?? sc?.LocationName, loc?.Address, sc?.TimeOfDay);
        }
        var call = day.CallTime;
        string Fmt(TimeOnly? t) => t?.ToString("HH:mm") ?? "TBC";
        var castNumbers = works.SelectMany(x => data.CastNumbersFor(x.SceneId)).Distinct().OrderBy(n => n).ToList();
        var cast = castNumbers.Select(n => data.Cast.First(c => c.Number == n))
            .Select(c => new CallSheetCast(c.Number, c.Character, c.Performer, Fmt(call?.AddMinutes(-45)))).ToList();
        var crew = data.Resources.Values.Where(r => r.Category == ResourceCategory.Crew && r.Status != ResourceStatus.Released)
            .OrderBy(r => r.Department).ThenBy(r => r.Name)
            .Select(r => new CallSheetCrew(r.Department ?? "General", r.Role, r.Name, Fmt(r.Department is "Camera" or "Grip" or "Electric" or "Production" ? call?.AddMinutes(-30) : call))).ToList();
        var sceneIds = works.Select(x => x.SceneId).ToHashSet();
        var reqs = await Db.Requirements.AsNoTracking()
            .Where(r => r.ProjectId == projectId && r.SceneId != null && sceneIds.Contains(r.SceneId!.Value) && r.ReviewState == ReviewState.Confirmed &&
                        r.Category != ResourceCategory.Cast && r.Category != ResourceCategory.Location)
            .ToListAsync(ct);
        var requirements = reqs.GroupBy(r => r.Category.ToString()).OrderBy(g => g.Key)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(r => r.Quantity > 1 ? $"{r.Name} ×{r.Quantity}" : r.Name).Distinct().OrderBy(x => x).ToList());
        var locations = works.Where(x => x.LocationResourceId is not null).Select(x => data.Resources.GetValueOrDefault(x.LocationResourceId!.Value))
            .Where(r => r is not null).DistinctBy(r => r!.Id).Select(r => r!.Address is null ? r.Name : $"{r.Name}: {r.Address}").ToList();
        var next = ordered.SkipWhile(d => d.Id != day.Id).Skip(1).FirstOrDefault();
        var advance = next is null ? [] : data.Works.Where(x => x.ShootingDayId == next.Id).OrderBy(x => x.OrderKey, StringComparer.Ordinal).Select(SceneLine).ToList();
        var eighths = works.Sum(x => data.Pages.GetValueOrDefault(x.SceneId));
        var warnings = Validate(s, data).Where(i => i.DayId == day.Id && i.Severity != "info").Select(i => i.Message).ToList();
        return new CallSheetDto(day.Id, project.Title, s.Label, day.DayNumber, ordered.Count, day.Date, day.Unit, call?.ToString("HH:mm"), day.WrapTime?.ToString("HH:mm"),
            day.Sunrise, day.Sunset, day.WeatherForecast, day.Notes, works.Select(SceneLine).ToList(), cast, crew, requirements, locations, advance,
            ScriptMetrics.FormatEighths(eighths), warnings);
    }

    // ---------- Cross-module read helpers ----------
    /// <summary>Work days per resource in a schedule: cast via character or allocation, locations via scheduled work.</summary>
    public async Task<(Dictionary<Guid, int> ResourceDays, int TotalDays)> ResourceDaysAsync(Guid projectId, Guid scheduleId, CancellationToken ct)
    {
        var data = await LoadAsync(projectId, scheduleId, ct);
        var days = new Dictionary<Guid, HashSet<Guid>>();
        void Add(Guid res, Guid day) { if (!days.TryGetValue(res, out var set)) days[res] = set = []; set.Add(day); }
        foreach (var x in data.Works)
        {
            foreach (var r in data.ResourcesForScene(x.SceneId)) Add(r, x.ShootingDayId);
            if (x.LocationResourceId is { } l) Add(l, x.ShootingDayId);
        }
        return (days.ToDictionary(kv => kv.Key, kv => kv.Value.Count), data.Days.Count);
    }

    private sealed class BoardData
    {
        public required List<ShootingDay> Days { get; init; }
        public required List<ScheduledWork> Works { get; init; }
        public required Dictionary<Guid, Scene> Scenes { get; init; }
        public required Dictionary<Guid, int> Pages { get; init; }
        public required Dictionary<Guid, Resource> Resources { get; init; }
        public required Dictionary<Guid, List<Guid>> Featured { get; init; }
        /// <summary>Scene → resources allocated through confirmed requirements.</summary>
        public required Dictionary<Guid, List<Guid>> Allocated { get; init; }
        public required List<CastIndexEntry> Cast { get; init; }
        public required List<Availability> Availability { get; init; }

        public IReadOnlyList<int> CastNumbersFor(Guid sceneId) =>
            (Featured.GetValueOrDefault(sceneId) ?? []).Select(c => Cast.FirstOrDefault(x => x.CharacterId == c)?.Number ?? 0).Where(n => n > 0).OrderBy(n => n).ToList();

        public IEnumerable<Guid> ResourcesForScene(Guid sceneId)
        {
            foreach (var c in Featured.GetValueOrDefault(sceneId) ?? [])
                if (Cast.FirstOrDefault(x => x.CharacterId == c)?.ResourceId is { } r) yield return r;
            foreach (var r in Allocated.GetValueOrDefault(sceneId) ?? []) yield return r;
        }
    }

    private async Task<BoardData> LoadAsync(Guid projectId, Guid scheduleId, CancellationToken ct)
    {
        var days = await Db.ShootingDays.AsNoTracking().Where(d => d.ScheduleVersionId == scheduleId).ToListAsync(ct);
        var works = await Db.ScheduledWorks.AsNoTracking().Where(x => x.ScheduleVersionId == scheduleId).ToListAsync(ct);
        var scenes = await Db.Scenes.AsNoTracking().Where(sc => sc.ProjectId == projectId && sc.Status != SceneStatus.Provisional).ToDictionaryAsync(sc => sc.Id, ct);
        var resources = await Db.Resources.AsNoTracking().Where(r => r.ProjectId == projectId).ToDictionaryAsync(r => r.Id, ct);
        var featured = await planning.FeaturedAsync(projectId, ct);
        var chars = await planning.CharacterNamesAsync(projectId, ct);
        var allocated = (await (from a in Db.Allocations.AsNoTracking()
                                where a.ProjectId == projectId
                                join r in Db.Requirements on a.RequirementId equals r.Id
                                where r.SceneId != null && r.ReviewState == ReviewState.Confirmed
                                select new { SceneId = r.SceneId!.Value, a.ResourceId }).ToListAsync(ct))
            .GroupBy(x => x.SceneId).ToDictionary(g => g.Key, g => g.Select(x => x.ResourceId).Distinct().ToList());
        // Cast numbers by number of scenes (the usual "billing by workload" convention), ties by name.
        var sceneCount = featured.Where(kv => scenes.TryGetValue(kv.Key, out var sc) && sc.Status != SceneStatus.Retired)
            .SelectMany(kv => kv.Value).GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
        var performers = resources.Values.Where(r => r.Category == ResourceCategory.Cast && r.CharacterId is not null && r.Status != ResourceStatus.Released)
            .GroupBy(r => r.CharacterId!.Value).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.Status == ResourceStatus.Confirmed).First());
        var cast = sceneCount.OrderByDescending(kv => kv.Value).ThenBy(kv => chars.GetValueOrDefault(kv.Key))
            .Select((kv, i) => new CastIndexEntry(i + 1, kv.Key, chars.GetValueOrDefault(kv.Key, "?"), performers.GetValueOrDefault(kv.Key)?.Id,
                performers.GetValueOrDefault(kv.Key)?.Name, kv.Value)).ToList();
        var availability = await Db.Availabilities.AsNoTracking().Where(a => a.ProjectId == projectId).ToListAsync(ct);
        return new BoardData
        {
            Days = days, Works = works, Scenes = scenes, Pages = await ShotService.PageEighthsAsync(Db, projectId, ct), Resources = resources,
            Featured = featured, Allocated = allocated, Cast = cast, Availability = availability,
        };
    }

    /// <summary>Call-to-wrap minutes. A wrap earlier than call means the day runs past midnight (night shoots).</summary>
    private static int Window(ScheduleVersion s, ShootingDay d) =>
        d.CallTime is { } c && d.WrapTime is { } wr && wr != c
            ? (int)(wr > c ? (wr - c).TotalMinutes : TimeSpan.FromHours(24).TotalMinutes - (c - wr).TotalMinutes)
            : s.WorkdayMinutes;

    private static bool Overnight(ShootingDay d) => d.CallTime is { } c && d.WrapTime is { } wr && wr < c;

    /// <summary>Deterministic checks (spec §20 MVP). Hard conflicts are errors; nothing is ever silently relaxed.</summary>
    private static List<ScheduleIssue> Validate(ScheduleVersion s, BoardData data)
    {
        var issues = new List<ScheduleIssue>();
        var dayById = data.Days.ToDictionary(d => d.Id);
        foreach (var d in data.Days)
        {
            var works = data.Works.Where(x => x.ShootingDayId == d.Id).ToList();
            var minutes = works.Sum(x => x.EstimatedMinutes ?? 0);
            var window = Window(s, d);
            if (minutes > window) issues.Add(new("warning", "day_overload", $"Day {d.DayNumber} plans {minutes} min of work in a {window} min window.", d.Id, null, null, null));
            if (works.Any(x => x.EstimatedMinutes is null)) issues.Add(new("info", "missing_estimate", $"Day {d.DayNumber}: {works.Count(x => x.EstimatedMinutes is null)} strip(s) have no time estimate; the day total is a lower bound.", d.Id, null, null, null));
            var locs = works.Where(x => x.LocationResourceId is not null).Select(x => x.LocationResourceId).Distinct().Count();
            if (locs > 1) issues.Add(new("info", "company_move", $"Day {d.DayNumber} includes {locs - 1} company move(s).", d.Id, null, null, null));
            if (d.CallTime is { } c && d.WrapTime is { } wr && wr == c) issues.Add(new("warning", "invalid_window", $"Day {d.DayNumber}: call and wrap are the same time.", d.Id, null, null, null));
            if (Window(s, d) > 14 * 60) issues.Add(new("warning", "long_day", $"Day {d.DayNumber} is scheduled for {Window(s, d) / 60.0:0.#} hours, call to wrap.", d.Id, null, null, null));
        }
        foreach (var dup in data.Days.GroupBy(d => (d.Date, d.Unit)).Where(g => g.Count() > 1))
            issues.Add(new("warning", "duplicate_day", $"{dup.Count()} shooting days share {dup.Key.Date:yyyy-MM-dd} for the {dup.Key.Unit} unit.", dup.First().Id, null, null, null));

        // Cross-unit exclusive-resource double-booking on the same calendar date (spec §20).
        foreach (var sameDate in data.Days.GroupBy(d => d.Date).Where(g => g.Count() > 1))
        {
            var seenOnDate = new Dictionary<Guid, (ShootingDay Day, Guid SceneId)>();
            foreach (var d in sameDate)
            {
                var dayResources = new Dictionary<Guid, Guid>();
                foreach (var w in data.Works.Where(x => x.ShootingDayId == d.Id))
                {
                    foreach (var rid in data.ResourcesForScene(w.SceneId)) dayResources.TryAdd(rid, w.SceneId);
                    if (w.LocationResourceId is { } loc) dayResources.TryAdd(loc, w.SceneId);
                }
                foreach (var (rid, sceneId) in dayResources)
                {
                    if (seenOnDate.TryGetValue(rid, out var prev) && prev.Day.Id != d.Id)
                    {
                        var name = data.Resources.GetValueOrDefault(rid)?.Name ?? "A resource";
                        issues.Add(new("error", "resource_double_booked",
                            $"{sameDate.Key:MMM d}: {name} is double-booked across {prev.Day.Unit} (Day {prev.Day.DayNumber}) and {d.Unit} (Day {d.DayNumber}).",
                            d.Id, null, sceneId, rid));
                    }
                    else seenOnDate[rid] = (d, sceneId);
                }
            }
        }

        // Turnaround / rest-window check between consecutive shooting days on the same unit (< 10 hours).
        foreach (var unitGroup in data.Days.GroupBy(d => d.Unit))
        {
            var ordered = unitGroup.OrderBy(d => d.Date).ThenBy(d => d.DayNumber).ToList();
            for (var i = 0; i + 1 < ordered.Count; i++)
            {
                var cur = ordered[i];
                var nxt = ordered[i + 1];
                if (nxt.Date != cur.Date.AddDays(1)) continue;
                if (cur.CallTime is not { } curCall || cur.WrapTime is not { } curWrap || nxt.CallTime is not { } nxtCall) continue;
                var curEndDt = cur.Date.ToDateTime(curWrap);
                if (curWrap < curCall) curEndDt = curEndDt.AddDays(1);
                var nxtStartDt = nxt.Date.ToDateTime(nxtCall);
                var restMinutes = (int)(nxtStartDt - curEndDt).TotalMinutes;
                if (restMinutes < 600)
                    issues.Add(new("warning", "short_turnaround",
                        $"Turnaround between Day {cur.DayNumber} wrap ({curWrap:HH:mm}) and Day {nxt.DayNumber} call ({nxtCall:HH:mm}) is {restMinutes / 60.0:0.#}h (< 10h).",
                        nxt.Id, null, null, null));
            }
        }
        foreach (var g in data.Works.GroupBy(x => x.SceneId).Where(g => g.Count() > 1 && g.Count(x => x.Status != WorkStatus.Partial && x.Status != WorkStatus.NotShot) > 1))
        {
            var sc = data.Scenes.GetValueOrDefault(g.Key);
            issues.Add(new("warning", "scene_scheduled_twice", $"Scene {sc?.SceneNumber ?? "?"} is scheduled {g.Count()} times. Mark split parts as Partial.", null, g.First().Id, g.Key, null));
        }
        foreach (var x in data.Works)
        {
            var sc = data.Scenes.GetValueOrDefault(x.SceneId);
            var d = dayById.GetValueOrDefault(x.ShootingDayId);
            if (d is null) continue;
            if (sc is null || sc.Status == SceneStatus.Retired)
                issues.Add(new("error", "retired_scene", $"Day {d.DayNumber}: scene {sc?.SceneNumber ?? "?"} was retired from the script but is still scheduled.", d.Id, x.Id, x.SceneId, null));
            var needed = data.ResourcesForScene(x.SceneId).ToList();
            if (x.LocationResourceId is { } l) needed.Add(l);
            foreach (var rid in needed.Distinct())
            {
                var hit = data.Availability.Where(a => a.ResourceId == rid && a.StartDate <= d.Date && a.EndDate >= d.Date && a.Status != AvailabilityStatus.Available)
                    .OrderByDescending(a => a.Status).FirstOrDefault();
                if (hit is null) continue;
                var name = data.Resources.GetValueOrDefault(rid)?.Name ?? "A resource";
                issues.Add(hit.Status == AvailabilityStatus.Unavailable
                    ? new("error", "resource_unavailable", $"Day {d.DayNumber} ({d.Date:MMM d}): {name} is unavailable but needed for scene {sc?.SceneNumber}.", d.Id, x.Id, x.SceneId, rid)
                    : new("warning", "resource_tentative", $"Day {d.DayNumber} ({d.Date:MMM d}): {name} is only tentatively available for scene {sc?.SceneNumber}.", d.Id, x.Id, x.SceneId, rid));
            }
            if (sc?.Setting is "EXT" or "INT./EXT." or "I/E" && (sc.TimeOfDay?.Contains("NIGHT", StringComparison.OrdinalIgnoreCase) ?? false) &&
                !Overnight(d) && d.WrapTime is { } wrap && d.Sunset is { } sunset && TimeOnly.TryParse(sunset, out var ss) && wrap < ss.AddMinutes(30))
                issues.Add(new("warning", "night_exterior_before_dark", $"Day {d.DayNumber}: exterior night scene {sc.SceneNumber} but wrap ({wrap:HH:mm}) is before dark (sunset {sunset}).", d.Id, x.Id, x.SceneId, null));
        }
        return issues.OrderBy(i => i.Severity switch { "error" => 0, "warning" => 1, _ => 2 }).ToList();
    }

    public async Task<string> ExportCsvAsync(Guid projectId, Guid scheduleId, CancellationToken ct)
    {
        var board = await BoardAsync(projectId, scheduleId, ct);
        var rows = new List<IEnumerable<object?>>
        {
            new object?[] { "Day", "Date", "Unit", "Call", "Wrap", "Scene", "Heading", "Setting", "Time", "Pages", "Est. Min", "Cast #", "Location", "Status", "Note" },
        };
        foreach (var d in board.Days)
        {
            if (d.Strips.Count == 0)
                rows.Add(new object?[] { d.DayNumber, d.Date.ToString("yyyy-MM-dd"), d.Unit, d.CallTime?.ToString("HH:mm"), d.WrapTime?.ToString("HH:mm"), "", "(empty day)", "", "", "0/8", 0, "", "", "", d.Notes });
            foreach (var st in d.Strips)
                rows.Add(new object?[] { d.DayNumber, d.Date.ToString("yyyy-MM-dd"), d.Unit, d.CallTime?.ToString("HH:mm"), d.WrapTime?.ToString("HH:mm"),
                    st.SceneNumber, st.Heading ?? st.Title, st.Setting, st.TimeOfDay, st.Pages, st.EstimatedMinutes, string.Join(" ", st.Cast), st.Location ?? st.StoryLocation, st.Status, st.Note });
        }
        foreach (var u in board.Unscheduled)
            rows.Add(new object?[] { "Unscheduled", "", "", "", "", u.SceneNumber, u.Heading ?? u.Title, u.Setting, u.TimeOfDay, u.Pages, "", string.Join(" ", u.Cast), "", "Unscheduled", "" });
        return ProjectQuery.Csv(rows);
    }

    private async Task<ScheduleSummaryDto> SummaryAsync(ScheduleVersion s, CancellationToken ct)
    {
        var days = await Db.ShootingDays.AsNoTracking().Where(d => d.ScheduleVersionId == s.Id).Select(d => d.Date).ToListAsync(ct);
        var scheduled = await Db.ScheduledWorks.AsNoTracking().Where(x => x.ScheduleVersionId == s.Id).Select(x => x.SceneId).Distinct().CountAsync(ct);
        var total = await Db.Scenes.CountAsync(sc => sc.ProjectId == s.ProjectId && (sc.Status == SceneStatus.Draft || sc.Status == SceneStatus.Approved), ct);
        return new ScheduleSummaryDto(s.Id, s.Label, s.State.ToString(), s.ParentId, s.Notes, s.WorkdayMinutes, days.Count,
            days.Count == 0 ? null : days.Min(), days.Count == 0 ? null : days.Max(), scheduled, total, s.Version, s.UpdatedAt);
    }

    private async Task<ScheduleVersion> EditableAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        var s = await Db.ScheduleVersions.GetAsync(projectId, id, "Schedule", ct);
        if (s.State != ScheduleState.Draft) throw new ConflictException("schedule_locked", "This schedule is locked. Branch it to try changes.");
        return s;
    }

    private async Task LocationAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        var r = await Db.Resources.AsNoTracking().GetAsync(projectId, id, "Location", ct);
        if (r.Category != ResourceCategory.Location) throw new DomainValidationException("not_a_location", "Choose a location resource.");
    }

    private async Task<string> KeyAfterAsync(Guid dayId, Guid? afterId, Guid? moving, CancellationToken ct)
    {
        var keys = await Db.ScheduledWorks.AsNoTracking().Where(x => x.ShootingDayId == dayId && x.Id != moving)
            .OrderBy(x => x.OrderKey).Select(x => new { x.Id, x.OrderKey }).ToListAsync(ct);
        if (afterId is null) return OrderKeys.Between(null, keys.FirstOrDefault()?.OrderKey);
        var idx = keys.FindIndex(k => k.Id == afterId);
        if (idx < 0) throw new NotFoundException("Scheduled work", afterId.Value);
        return OrderKeys.Between(keys[idx].OrderKey, idx + 1 < keys.Count ? keys[idx + 1].OrderKey : null);
    }
}
