using FilmOS.Application.Production;
using FilmOS.Production;

namespace FilmOS.Api;

/// <summary>Endpoints for Screenwriter, Director's Studio, PreCut, Production Planner, Budget Manager, Set Operations and Post Studio.</summary>
public static class ProductionEndpoints
{
    private static IResult Csv(string content, string name) => Results.File(System.Text.Encoding.UTF8.GetBytes(content), "text/csv; charset=utf-8", name);

    public static void MapProductionEndpoints(this RouteGroupBuilder p)
    {
        // ---------- Screenwriter ----------
        var sw = p.MapGroup("/script-drafts").WithTags("Screenwriter");
        sw.MapGet("/", (Guid projectId, ScriptService s, CancellationToken ct) => s.ListAsync(projectId, ct));
        sw.MapGet("/mine", (Guid projectId, ScriptService s, CancellationToken ct) => s.MineAsync(projectId, ct));
        sw.MapGet("/{id:guid}", (Guid projectId, Guid id, ScriptService s, CancellationToken ct) => s.GetAsync(projectId, id, ct));
        sw.MapPut("/{id:guid}", (Guid projectId, Guid id, SaveDraftRequest r, ScriptService s, CancellationToken ct) => s.SaveAsync(projectId, id, r, ct));
        sw.MapPost("/{id:guid}/reset", (Guid projectId, Guid id, ResetDraftRequest r, ScriptService s, CancellationToken ct) => s.ResetAsync(projectId, id, r, ct));
        sw.MapPost("/{id:guid}/publish", (Guid projectId, Guid id, PublishDraftRequest r, ScriptService s, CancellationToken ct) => s.PublishAsync(projectId, id, r, ct));
        sw.MapGet("/{id:guid}/fountain", async (Guid projectId, Guid id, bool? markers, ScriptService s, CancellationToken ct) =>
            Results.Text(await s.FountainAsync(projectId, id, markers ?? true, ct), "text/plain; charset=utf-8"));

        // ---------- Director's Studio ----------
        var shots = p.MapGroup("/shots").WithTags("Director's Studio");
        shots.MapGet("/", (Guid projectId, Guid? sceneId, ShotService s, CancellationToken ct) => s.ListAsync(projectId, sceneId, ct));
        shots.MapPost("/", async (Guid projectId, UpsertShotRequest r, ShotService s, CancellationToken ct) => Results.Created("", await s.CreateAsync(projectId, r, ct)));
        shots.MapGet("/{id:guid}", (Guid projectId, Guid id, ShotService s, CancellationToken ct) => s.GetAsync(projectId, id, ct));
        shots.MapPatch("/{id:guid}", (Guid projectId, Guid id, UpsertShotRequest r, ShotService s, CancellationToken ct) => s.UpdateAsync(projectId, id, r, ct));
        shots.MapPost("/{id:guid}/move", (Guid projectId, Guid id, MoveShotRequest r, ShotService s, CancellationToken ct) => s.MoveAsync(projectId, id, r, ct));
        p.MapGet("/coverage", (Guid projectId, ShotService s, CancellationToken ct) => s.CoverageAsync(projectId, ct)).WithTags("Director's Studio");
        p.MapGet("/shot-list.csv", async (Guid projectId, ShotService s, CancellationToken ct) => Csv(await s.ShotListCsvAsync(projectId, ct), "shot-list.csv")).WithTags("Director's Studio");

        // ---------- PreCut ----------
        var ed = p.MapGroup("/editorial-sequences").WithTags("PreCut");
        ed.MapGet("/", (Guid projectId, EditorialService s, CancellationToken ct) => s.ListAsync(projectId, ct));
        ed.MapPost("/", async (Guid projectId, CreateSequenceRequest r, EditorialService s, CancellationToken ct) => Results.Created("", await s.CreateAsync(projectId, r, ct)));
        ed.MapGet("/compare", (Guid projectId, Guid a, Guid b, EditorialService s, CancellationToken ct) => s.CompareAsync(projectId, a, b, ct));
        ed.MapGet("/{id:guid}", (Guid projectId, Guid id, EditorialService s, CancellationToken ct) => s.GetAsync(projectId, id, ct));
        ed.MapPatch("/{id:guid}", (Guid projectId, Guid id, UpdateSequenceRequest r, EditorialService s, CancellationToken ct) => s.UpdateAsync(projectId, id, r, ct));
        ed.MapPost("/{id:guid}/duplicate", (Guid projectId, Guid id, DuplicateSequenceRequest r, EditorialService s, CancellationToken ct) => s.DuplicateAsync(projectId, id, r, ct));
        ed.MapGet("/{id:guid}/otio", (Guid projectId, Guid id, EditorialService s, CancellationToken ct) => s.ExportOtioAsync(projectId, id, ct));
        ed.MapPost("/{id:guid}/clips", (Guid projectId, Guid id, UpsertClipRequest r, EditorialService s, CancellationToken ct) => s.AddClipAsync(projectId, id, r, ct));
        ed.MapPatch("/{id:guid}/clips/{clipId:guid}", (Guid projectId, Guid id, Guid clipId, UpsertClipRequest r, EditorialService s, CancellationToken ct) => s.UpdateClipAsync(projectId, id, clipId, r, ct));
        ed.MapPost("/{id:guid}/clips/{clipId:guid}/split", (Guid projectId, Guid id, Guid clipId, SplitClipRequest r, EditorialService s, CancellationToken ct) => s.SplitClipAsync(projectId, id, clipId, r, ct));
        ed.MapDelete("/{id:guid}/clips/{clipId:guid}", (Guid projectId, Guid id, Guid clipId, bool? ripple, EditorialService s, CancellationToken ct) => s.DeleteClipAsync(projectId, id, clipId, ripple ?? false, ct));

        // ---------- Production Planner: breakdown and resources ----------
        var pl = p.MapGroup("").WithTags("Production Planner");
        pl.MapGet("/resources", (Guid projectId, ResourceCategory? category, PlanningService s, CancellationToken ct) => s.ResourcesAsync(projectId, category, ct));
        pl.MapPost("/resources", async (Guid projectId, UpsertResourceRequest r, PlanningService s, CancellationToken ct) => Results.Created("", await s.CreateResourceAsync(projectId, r, ct)));
        pl.MapPatch("/resources/{id:guid}", (Guid projectId, Guid id, UpsertResourceRequest r, PlanningService s, CancellationToken ct) => s.UpdateResourceAsync(projectId, id, r, ct));
        pl.MapGet("/requirements", (Guid projectId, Guid? sceneId, PlanningService s, CancellationToken ct) => s.RequirementsAsync(projectId, sceneId, ct));
        pl.MapPost("/requirements", async (Guid projectId, UpsertRequirementRequest r, PlanningService s, CancellationToken ct) => Results.Created("", await s.CreateRequirementAsync(projectId, r, ct)));
        pl.MapPost("/requirements/suggest", (Guid projectId, PlanningService s, CancellationToken ct) => s.SuggestAsync(projectId, ct));
        pl.MapPatch("/requirements/{id:guid}", (Guid projectId, Guid id, UpsertRequirementRequest r, PlanningService s, CancellationToken ct) => s.UpdateRequirementAsync(projectId, id, r, ct));
        pl.MapPost("/requirements/{id:guid}/allocations", (Guid projectId, Guid id, AllocateRequest r, PlanningService s, CancellationToken ct) => s.AllocateAsync(projectId, id, r, ct));
        pl.MapDelete("/requirements/{id:guid}/allocations/{allocationId:guid}", (Guid projectId, Guid id, Guid allocationId, PlanningService s, CancellationToken ct) => s.DeallocateAsync(projectId, id, allocationId, ct));
        pl.MapGet("/breakdown", (Guid projectId, PlanningService s, CancellationToken ct) => s.BreakdownAsync(projectId, ct));
        pl.MapGet("/breakdown.csv", async (Guid projectId, PlanningService s, CancellationToken ct) => Csv(await s.BreakdownCsvAsync(projectId, ct), "breakdown.csv"));
        pl.MapGet("/availability", (Guid projectId, Guid? resourceId, PlanningService s, CancellationToken ct) => s.AvailabilityAsync(projectId, resourceId, ct));
        pl.MapPost("/availability", (Guid projectId, UpsertAvailabilityRequest r, PlanningService s, CancellationToken ct) => s.AddAvailabilityAsync(projectId, r, ct));
        pl.MapDelete("/availability/{id:guid}", async (Guid projectId, Guid id, PlanningService s, CancellationToken ct) => { await s.RemoveAvailabilityAsync(projectId, id, ct); return Results.NoContent(); });

        // ---------- Production Planner: schedule and call sheets ----------
        var sc = p.MapGroup("/schedules").WithTags("Production Planner");
        sc.MapGet("/", (Guid projectId, ScheduleService s, CancellationToken ct) => s.ListAsync(projectId, ct));
        sc.MapPost("/", (Guid projectId, CreateScheduleRequest r, ScheduleService s, CancellationToken ct) => s.CreateAsync(projectId, r, ct));
        sc.MapGet("/{id:guid}", (Guid projectId, Guid id, ScheduleService s, CancellationToken ct) => s.BoardAsync(projectId, id, ct));
        sc.MapGet("/{id:guid}/export.csv", async (Guid projectId, Guid id, ScheduleService s, CancellationToken ct) => Csv(await s.ExportCsvAsync(projectId, id, ct), "stripboard.csv"));
        sc.MapPatch("/{id:guid}", (Guid projectId, Guid id, UpdateScheduleRequest r, ScheduleService s, CancellationToken ct) => s.UpdateAsync(projectId, id, r, ct));
        sc.MapPost("/{id:guid}/branch", (Guid projectId, Guid id, BranchScheduleRequest r, ScheduleService s, CancellationToken ct) => s.BranchAsync(projectId, id, r, ct));
        sc.MapPost("/{id:guid}/days", (Guid projectId, Guid id, UpsertDayRequest r, ScheduleService s, CancellationToken ct) => s.AddDayAsync(projectId, id, r, ct));
        sc.MapPatch("/{id:guid}/days/{dayId:guid}", (Guid projectId, Guid id, Guid dayId, UpsertDayRequest r, ScheduleService s, CancellationToken ct) => s.UpdateDayAsync(projectId, id, dayId, r, ct));
        sc.MapDelete("/{id:guid}/days/{dayId:guid}", (Guid projectId, Guid id, Guid dayId, ScheduleService s, CancellationToken ct) => s.DeleteDayAsync(projectId, id, dayId, ct));
        sc.MapPost("/{id:guid}/works", (Guid projectId, Guid id, AddWorkRequest r, ScheduleService s, CancellationToken ct) => s.AddWorkAsync(projectId, id, r, ct));
        sc.MapPost("/{id:guid}/works/{workId:guid}/move", (Guid projectId, Guid id, Guid workId, MoveWorkRequest r, ScheduleService s, CancellationToken ct) => s.MoveWorkAsync(projectId, id, workId, r, ct));
        sc.MapPatch("/{id:guid}/works/{workId:guid}", (Guid projectId, Guid id, Guid workId, UpdateWorkRequest r, ScheduleService s, CancellationToken ct) => s.UpdateWorkAsync(projectId, id, workId, r, ct));
        sc.MapDelete("/{id:guid}/works/{workId:guid}", (Guid projectId, Guid id, Guid workId, ScheduleService s, CancellationToken ct) => s.RemoveWorkAsync(projectId, id, workId, ct));
        sc.MapGet("/{id:guid}/progress", (Guid projectId, Guid id, SetService s, CancellationToken ct) => s.ProgressAsync(projectId, id, ct)).WithTags("Set Operations");

        var days = p.MapGroup("/shooting-days/{dayId:guid}");
        days.MapGet("/call-sheet", (Guid projectId, Guid dayId, ScheduleService s, CancellationToken ct) => s.CallSheetPreviewAsync(projectId, dayId, ct)).WithTags("Production Planner");
        days.MapGet("/call-sheets", (Guid projectId, Guid dayId, ScheduleService s, CancellationToken ct) => s.CallSheetRevisionsAsync(projectId, dayId, ct)).WithTags("Production Planner");
        days.MapPost("/call-sheets", (Guid projectId, Guid dayId, IssueCallSheetRequest r, ScheduleService s, CancellationToken ct) => s.IssueCallSheetAsync(projectId, dayId, r, ct)).WithTags("Production Planner");
        days.MapGet("/daily-report", (Guid projectId, Guid dayId, SetService s, CancellationToken ct) => s.DailyReportAsync(projectId, dayId, ct)).WithTags("Set Operations");
        days.MapGet("/daily-report.csv", async (Guid projectId, Guid dayId, SetService s, CancellationToken ct) => Csv(await s.DailyReportCsvAsync(projectId, dayId, ct), "daily-report.csv")).WithTags("Set Operations");
        days.MapPut("/daily-report", (Guid projectId, Guid dayId, UpsertDailyReportRequest r, SetService s, CancellationToken ct) => s.SaveDailyReportAsync(projectId, dayId, r, ct)).WithTags("Set Operations");

        // ---------- Budget Manager ----------
        var bu = p.MapGroup("/budgets").WithTags("Budget Manager");
        bu.MapGet("/", (Guid projectId, BudgetService s, CancellationToken ct) => s.ListAsync(projectId, ct));
        bu.MapPost("/", (Guid projectId, CreateBudgetRequest r, BudgetService s, CancellationToken ct) => s.CreateAsync(projectId, r, ct));
        bu.MapGet("/compare", (Guid projectId, Guid a, Guid b, BudgetService s, CancellationToken ct) => s.CompareAsync(projectId, a, b, ct));
        bu.MapGet("/{id:guid}", (Guid projectId, Guid id, BudgetService s, CancellationToken ct) => s.ReportAsync(projectId, id, ct));
        bu.MapPatch("/{id:guid}", (Guid projectId, Guid id, UpdateBudgetRequest r, BudgetService s, CancellationToken ct) => s.UpdateAsync(projectId, id, r, ct));
        bu.MapGet("/{id:guid}/export.csv", async (Guid projectId, Guid id, BudgetService s, CancellationToken ct) => Csv(await s.CsvAsync(projectId, id, ct), "budget.csv"));
        bu.MapPost("/{id:guid}/lines", (Guid projectId, Guid id, UpsertBudgetLineRequest r, BudgetService s, CancellationToken ct) => s.AddLineAsync(projectId, id, r, ct));
        bu.MapPatch("/{id:guid}/lines/{lineId:guid}", (Guid projectId, Guid id, Guid lineId, UpsertBudgetLineRequest r, BudgetService s, CancellationToken ct) => s.UpdateLineAsync(projectId, id, lineId, r, ct));
        bu.MapDelete("/{id:guid}/lines/{lineId:guid}", (Guid projectId, Guid id, Guid lineId, BudgetService s, CancellationToken ct) => s.DeleteLineAsync(projectId, id, lineId, ct));
        bu.MapPost("/{id:guid}/costs", (Guid projectId, Guid id, UpsertCostRequest r, BudgetService s, CancellationToken ct) => s.AddCostAsync(projectId, id, r, ct));
        bu.MapPatch("/{id:guid}/costs/{costId:guid}", (Guid projectId, Guid id, Guid costId, UpsertCostRequest r, BudgetService s, CancellationToken ct) => s.UpdateCostAsync(projectId, id, costId, r, ct));
        bu.MapPost("/{id:guid}/scenarios", (Guid projectId, Guid id, CreateScenarioRequest r, BudgetService s, CancellationToken ct) => s.CreateScenarioAsync(projectId, id, r, ct));
        bu.MapPost("/{id:guid}/derive-from-schedule", (Guid projectId, Guid id, bool? apply, BudgetService s, CancellationToken ct) => s.DeriveFromScheduleAsync(projectId, id, apply ?? false, ct));

        // ---------- Set Operations ----------
        var so = p.MapGroup("").WithTags("Set Operations");
        so.MapGet("/takes", (Guid projectId, Guid? shotId, Guid? sceneId, Guid? dayId, SetService s, CancellationToken ct) => s.TakesAsync(projectId, shotId, sceneId, dayId, ct));
        so.MapGet("/takes.csv", async (Guid projectId, Guid? dayId, SetService s, CancellationToken ct) => Csv(await s.TakesCsvAsync(projectId, dayId, ct), "takes.csv"));
        so.MapPost("/takes", async (Guid projectId, UpsertTakeRequest r, SetService s, CancellationToken ct) => Results.Created("", await s.CreateTakeAsync(projectId, r, ct)));
        so.MapPatch("/takes/{id:guid}", (Guid projectId, Guid id, UpsertTakeRequest r, SetService s, CancellationToken ct) => s.UpdateTakeAsync(projectId, id, r, ct));
        so.MapGet("/continuity", (Guid projectId, Guid? sceneId, SetService s, CancellationToken ct) => s.ContinuityAsync(projectId, sceneId, ct));
        so.MapPost("/continuity", (Guid projectId, UpsertContinuityRequest r, SetService s, CancellationToken ct) => s.AddContinuityAsync(projectId, r, ct));
        so.MapPatch("/continuity/{id:guid}", (Guid projectId, Guid id, UpsertContinuityRequest r, SetService s, CancellationToken ct) => s.UpdateContinuityAsync(projectId, id, r, ct));

        // ---------- Post Studio ----------
        var po = p.MapGroup("").WithTags("Post Studio");
        po.MapGet("/post/overview", (Guid projectId, PostService s, CancellationToken ct) => s.OverviewAsync(projectId, ct));
        po.MapGet("/media-assets", (Guid projectId, MediaKind? kind, Guid? takeId, PostService s, CancellationToken ct) => s.MediaAsync(projectId, kind, takeId, ct));
        po.MapPost("/media-assets", (Guid projectId, UpsertMediaRequest r, PostService s, CancellationToken ct) => s.CreateMediaAsync(projectId, r, ct));
        po.MapPost("/media-assets/manifest", (Guid projectId, ManifestIngestRequest r, PostService s, CancellationToken ct) => s.IngestManifestAsync(projectId, r, ct));
        po.MapPatch("/media-assets/{id:guid}", (Guid projectId, Guid id, UpsertMediaRequest r, PostService s, CancellationToken ct) => s.UpdateMediaAsync(projectId, id, r, ct));
        po.MapGet("/review-notes", (Guid projectId, Guid? assetId, Guid? sequenceId, PostService s, CancellationToken ct) => s.NotesAsync(projectId, assetId, sequenceId, ct));
        po.MapPost("/review-notes", (Guid projectId, UpsertReviewNoteRequest r, PostService s, CancellationToken ct) => s.AddNoteAsync(projectId, r, ct));
        po.MapPatch("/review-notes/{id:guid}", (Guid projectId, Guid id, UpsertReviewNoteRequest r, PostService s, CancellationToken ct) => s.UpdateNoteAsync(projectId, id, r, ct));
        po.MapGet("/post-tasks", (Guid projectId, PostService s, CancellationToken ct) => s.TasksAsync(projectId, ct));
        po.MapPost("/post-tasks", (Guid projectId, UpsertPostTaskRequest r, PostService s, CancellationToken ct) => s.AddTaskAsync(projectId, r, ct));
        po.MapPatch("/post-tasks/{id:guid}", (Guid projectId, Guid id, UpsertPostTaskRequest r, PostService s, CancellationToken ct) => s.UpdateTaskAsync(projectId, id, r, ct));
        po.MapGet("/deliverables", (Guid projectId, PostService s, CancellationToken ct) => s.DeliverablesAsync(projectId, ct));
        po.MapPost("/deliverables", (Guid projectId, UpsertDeliverableRequest r, PostService s, CancellationToken ct) => s.AddDeliverableAsync(projectId, r, ct));
        po.MapPatch("/deliverables/{id:guid}", (Guid projectId, Guid id, UpsertDeliverableRequest r, PostService s, CancellationToken ct) => s.UpdateDeliverableAsync(projectId, id, r, ct));
        po.MapGet("/rights", (Guid projectId, PostService s, CancellationToken ct) => s.RightsAsync(projectId, ct));
        po.MapPost("/rights", (Guid projectId, UpsertRightsRequest r, PostService s, CancellationToken ct) => s.AddRightsAsync(projectId, r, ct));
        po.MapPatch("/rights/{id:guid}", (Guid projectId, Guid id, UpsertRightsRequest r, PostService s, CancellationToken ct) => s.UpdateRightsAsync(projectId, id, r, ct));
        po.MapGet("/scenes/{sceneId:guid}/trace", (Guid projectId, Guid sceneId, PostService s, CancellationToken ct) => s.TraceSceneAsync(projectId, sceneId, ct));
    }
}
