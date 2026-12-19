import { CoreClient } from "./client";
import type * as P from "./production-types";

/** Full client: narrative and ontology (CoreClient) plus the production products. */
export class FilmOsClient extends CoreClient {
  // ---- Screenwriter ----
  myDraft = (pid: string) => this.request<P.ScriptDraft>("GET", `${this.p(pid)}/script-drafts/mine`);
  drafts = (pid: string) => this.request<P.ScriptDraft[]>("GET", `${this.p(pid)}/script-drafts`);
  draft = (pid: string, id: string) => this.request<P.ScriptDraft>("GET", `${this.p(pid)}/script-drafts/${id}`);
  saveDraft = (pid: string, id: string, body: { title?: string; titlePage?: Record<string, string>; scenes?: P.DraftScene[]; visibility?: "Private" | "Project"; expectedVersion?: number }) =>
    this.request<P.ScriptDraft>("PUT", `${this.p(pid)}/script-drafts/${id}`, body);
  resetDraft = (pid: string, id: string, body: { revisionId?: string; expectedVersion?: number }) =>
    this.request<P.ScriptDraft>("POST", `${this.p(pid)}/script-drafts/${id}/reset`, body);
  publishDraft = (pid: string, id: string, body: { label?: string; expectedVersion?: number }) =>
    this.request<P.PublishResult>("POST", `${this.p(pid)}/script-drafts/${id}/publish`, body);
  draftFountainUrl = (pid: string, id: string, markers = true) => `${this.p(pid)}/script-drafts/${id}/fountain?markers=${markers}`;
  draftFountain = async (pid: string, id: string, markers = true) => {
    const res = await fetch(this.url(this.draftFountainUrl(pid, id, markers)), { headers: this.authHeaders() });
    if (!res.ok) throw await this.parseError(res);
    return res.text();
  };

  // ---- Director's Studio ----
  shots = (pid: string, sceneId?: string) => this.request<P.Shot[]>("GET", `${this.p(pid)}/shots`, undefined, { sceneId });
  shot = (pid: string, id: string) => this.request<P.Shot>("GET", `${this.p(pid)}/shots/${id}`);
  createShot = (pid: string, body: P.ShotInput) => this.request<P.Shot>("POST", `${this.p(pid)}/shots`, body);
  updateShot = (pid: string, id: string, body: P.ShotInput) => this.request<P.Shot>("PATCH", `${this.p(pid)}/shots/${id}`, body);
  moveShot = (pid: string, id: string, afterShotId: string | null, expectedVersion?: number) =>
    this.request<P.Shot[]>("POST", `${this.p(pid)}/shots/${id}/move`, { afterShotId, expectedVersion });
  coverage = (pid: string) => this.request<P.SceneCoverage[]>("GET", `${this.p(pid)}/coverage`);
  shotListCsvUrl = (pid: string) => `${this.p(pid)}/shot-list.csv`;

  // ---- PreCut ----
  editorialSequences = (pid: string) => this.request<P.SequenceSummary[]>("GET", `${this.p(pid)}/editorial-sequences`);
  editorialSequence = (pid: string, id: string) => this.request<P.SequenceDetail>("GET", `${this.p(pid)}/editorial-sequences/${id}`);
  createEditorialSequence = (pid: string, body: { name: string; description?: string; narrativeVersionId?: string; defaultSceneSeconds?: number; frameRateNumerator?: number; frameRateDenominator?: number }) =>
    this.request<P.SequenceDetail>("POST", `${this.p(pid)}/editorial-sequences`, body);
  duplicateEditorialSequence = (pid: string, id: string, body: { name: string; description?: string }) =>
    this.request<P.SequenceDetail>("POST", `${this.p(pid)}/editorial-sequences/${id}/duplicate`, body);
  updateEditorialSequence = (pid: string, id: string, body: { name?: string; description?: string; state?: "Draft" | "Locked" | "Archived"; tracks?: P.TrackDef[]; expectedVersion?: number }) =>
    this.request<P.SequenceDetail>("PATCH", `${this.p(pid)}/editorial-sequences/${id}`, body);
  addClip = (pid: string, seq: string, body: P.ClipInput) => this.request<P.SequenceDetail>("POST", `${this.p(pid)}/editorial-sequences/${seq}/clips`, body);
  updateClip = (pid: string, seq: string, clip: string, body: P.ClipInput) =>
    this.request<P.SequenceDetail>("PATCH", `${this.p(pid)}/editorial-sequences/${seq}/clips/${clip}`, body);
  splitClip = (pid: string, seq: string, clip: string, atFrame: number) =>
    this.request<P.SequenceDetail>("POST", `${this.p(pid)}/editorial-sequences/${seq}/clips/${clip}/split`, { atFrame });
  deleteClip = (pid: string, seq: string, clip: string, ripple = false) =>
    this.request<P.SequenceDetail>("DELETE", `${this.p(pid)}/editorial-sequences/${seq}/clips/${clip}`, undefined, { ripple });
  compareEditorial = (pid: string, a: string, b: string) => this.request<P.SequenceComparison>("GET", `${this.p(pid)}/editorial-sequences/compare`, undefined, { a, b });
  exportOtio = (pid: string, id: string) => this.request<P.OtioExport>("GET", `${this.p(pid)}/editorial-sequences/${id}/otio`);

  // ---- Production Planner ----
  resources = (pid: string, category?: P.ResourceCategory) => this.request<P.Resource[]>("GET", `${this.p(pid)}/resources`, undefined, { category });
  createResource = (pid: string, body: P.ResourceInput) => this.request<P.Resource>("POST", `${this.p(pid)}/resources`, body);
  updateResource = (pid: string, id: string, body: P.ResourceInput) => this.request<P.Resource>("PATCH", `${this.p(pid)}/resources/${id}`, body);
  requirements = (pid: string, sceneId?: string) => this.request<P.Requirement[]>("GET", `${this.p(pid)}/requirements`, undefined, { sceneId });
  createRequirement = (pid: string, body: P.RequirementInput) => this.request<P.Requirement>("POST", `${this.p(pid)}/requirements`, body);
  updateRequirement = (pid: string, id: string, body: P.RequirementInput) => this.request<P.Requirement>("PATCH", `${this.p(pid)}/requirements/${id}`, body);
  suggestRequirements = (pid: string) => this.request<P.SuggestResult>("POST", `${this.p(pid)}/requirements/suggest`, {});
  allocate = (pid: string, requirementId: string, body: { resourceId: string; quantity?: number; notes?: string }) =>
    this.request<P.Requirement>("POST", `${this.p(pid)}/requirements/${requirementId}/allocations`, body);
  deallocate = (pid: string, requirementId: string, allocationId: string) =>
    this.request<P.Requirement>("DELETE", `${this.p(pid)}/requirements/${requirementId}/allocations/${allocationId}`);
  breakdown = (pid: string) => this.request<P.BreakdownScene[]>("GET", `${this.p(pid)}/breakdown`);
  breakdownCsvUrl = (pid: string) => `${this.p(pid)}/breakdown.csv`;
  availability = (pid: string, resourceId?: string) => this.request<P.Availability[]>("GET", `${this.p(pid)}/availability`, undefined, { resourceId });
  addAvailability = (pid: string, body: { resourceId: string; startDate: string; endDate: string; status: P.Availability["status"]; reason?: string }) =>
    this.request<P.Availability>("POST", `${this.p(pid)}/availability`, body);
  removeAvailability = (pid: string, id: string) => this.request<void>("DELETE", `${this.p(pid)}/availability/${id}`);

  schedules = (pid: string) => this.request<P.ScheduleSummary[]>("GET", `${this.p(pid)}/schedules`);
  schedule = (pid: string, id: string) => this.request<P.Stripboard>("GET", `${this.p(pid)}/schedules/${id}`);
  scheduleCsvUrl = (pid: string, id: string) => `${this.p(pid)}/schedules/${id}/export.csv`;
  createSchedule = (pid: string, body: { label: string; notes?: string; workdayMinutes?: number; startDate?: string; days?: number; skipWeekends?: boolean }) =>
    this.request<P.Stripboard>("POST", `${this.p(pid)}/schedules`, body);
  updateSchedule = (pid: string, id: string, body: { label?: string; notes?: string; workdayMinutes?: number; state?: P.ScheduleSummary["state"]; expectedVersion?: number }) =>
    this.request<P.Stripboard>("PATCH", `${this.p(pid)}/schedules/${id}`, body);
  branchSchedule = (pid: string, id: string, label: string) => this.request<P.Stripboard>("POST", `${this.p(pid)}/schedules/${id}/branch`, { label });
  addDay = (pid: string, id: string, body: P.DayInput) => this.request<P.Stripboard>("POST", `${this.p(pid)}/schedules/${id}/days`, body);
  updateDay = (pid: string, id: string, dayId: string, body: P.DayInput) => this.request<P.Stripboard>("PATCH", `${this.p(pid)}/schedules/${id}/days/${dayId}`, body);
  deleteDay = (pid: string, id: string, dayId: string) => this.request<P.Stripboard>("DELETE", `${this.p(pid)}/schedules/${id}/days/${dayId}`);
  addWork = (pid: string, id: string, body: { sceneId: string; shootingDayId: string; afterWorkId?: string | null; estimatedMinutes?: number; locationResourceId?: string; note?: string }) =>
    this.request<P.Stripboard>("POST", `${this.p(pid)}/schedules/${id}/works`, body);
  moveWork = (pid: string, id: string, workId: string, body: { shootingDayId: string; afterWorkId?: string | null; expectedVersion?: number }) =>
    this.request<P.Stripboard>("POST", `${this.p(pid)}/schedules/${id}/works/${workId}/move`, body);
  updateWork = (pid: string, id: string, workId: string, body: { estimatedMinutes?: number; locationResourceId?: string; status?: P.WorkStatus; note?: string; clearLocation?: boolean; expectedVersion?: number }) =>
    this.request<P.Stripboard>("PATCH", `${this.p(pid)}/schedules/${id}/works/${workId}`, body);
  removeWork = (pid: string, id: string, workId: string) => this.request<P.Stripboard>("DELETE", `${this.p(pid)}/schedules/${id}/works/${workId}`);
  callSheet = (pid: string, dayId: string) => this.request<P.CallSheet>("GET", `${this.p(pid)}/shooting-days/${dayId}/call-sheet`);
  callSheets = (pid: string, dayId: string) => this.request<P.CallSheetRevision[]>("GET", `${this.p(pid)}/shooting-days/${dayId}/call-sheets`);
  issueCallSheet = (pid: string, dayId: string, notes?: string) => this.request<P.CallSheetRevision>("POST", `${this.p(pid)}/shooting-days/${dayId}/call-sheets`, { notes });

  // ---- Budget Manager ----
  budgets = (pid: string) => this.request<P.BudgetSummary[]>("GET", `${this.p(pid)}/budgets`);
  budget = (pid: string, id: string) => this.request<P.BudgetReport>("GET", `${this.p(pid)}/budgets/${id}`);
  createBudget = (pid: string, body: { name: string; currency?: string; contingencyPercent?: number; scheduleVersionId?: string; assumptions?: string[]; notes?: string }) =>
    this.request<P.BudgetReport>("POST", `${this.p(pid)}/budgets`, body);
  updateBudget = (pid: string, id: string, body: { name?: string; contingencyPercent?: number; scheduleVersionId?: string; assumptions?: string[]; notes?: string; status?: P.BudgetSummary["status"]; expectedVersion?: number }) =>
    this.request<P.BudgetReport>("PATCH", `${this.p(pid)}/budgets/${id}`, body);
  addBudgetLine = (pid: string, id: string, body: P.BudgetLineInput) => this.request<P.BudgetReport>("POST", `${this.p(pid)}/budgets/${id}/lines`, body);
  updateBudgetLine = (pid: string, id: string, lineId: string, body: P.BudgetLineInput) => this.request<P.BudgetReport>("PATCH", `${this.p(pid)}/budgets/${id}/lines/${lineId}`, body);
  deleteBudgetLine = (pid: string, id: string, lineId: string) => this.request<P.BudgetReport>("DELETE", `${this.p(pid)}/budgets/${id}/lines/${lineId}`);
  addCost = (pid: string, id: string, body: P.CostInput) => this.request<P.BudgetReport>("POST", `${this.p(pid)}/budgets/${id}/costs`, body);
  updateCost = (pid: string, id: string, costId: string, body: P.CostInput) => this.request<P.BudgetReport>("PATCH", `${this.p(pid)}/budgets/${id}/costs/${costId}`, body);
  createScenario = (pid: string, id: string, body: { name: string; notes?: string; contingencyPercent?: number; scheduleVersionId?: string; overrides?: { lineId: string; quantity?: number; unitRate?: number; remove?: boolean }[]; assumptions?: string[] }) =>
    this.request<P.BudgetReport>("POST", `${this.p(pid)}/budgets/${id}/scenarios`, body);
  compareBudgets = (pid: string, a: string, b: string) => this.request<P.BudgetComparison>("GET", `${this.p(pid)}/budgets/compare`, undefined, { a, b });
  deriveBudget = (pid: string, id: string, apply = false) => this.request<P.DeriveResult>("POST", `${this.p(pid)}/budgets/${id}/derive-from-schedule`, {}, { apply });
  budgetCsvUrl = (pid: string, id: string) => `${this.p(pid)}/budgets/${id}/export.csv`;

  // ---- Set Operations ----
  takes = (pid: string, q?: { shotId?: string; sceneId?: string; dayId?: string }) => this.request<P.Take[]>("GET", `${this.p(pid)}/takes`, undefined, q);
  takesCsvUrl = (pid: string, dayId?: string) => `${this.p(pid)}/takes.csv${dayId ? `?dayId=${encodeURIComponent(dayId)}` : ""}`;
  logTake = (pid: string, body: P.TakeInput) => this.request<P.Take>("POST", `${this.p(pid)}/takes`, body);
  updateTake = (pid: string, id: string, body: P.TakeInput) => this.request<P.Take>("PATCH", `${this.p(pid)}/takes/${id}`, body);
  continuity = (pid: string, sceneId?: string) => this.request<P.ContinuityNote[]>("GET", `${this.p(pid)}/continuity`, undefined, { sceneId });
  addContinuity = (pid: string, body: { sceneId: string; shotId?: string; takeId?: string; category?: P.ContinuityCategory; text: string; imageUrl?: string }) =>
    this.request<P.ContinuityNote>("POST", `${this.p(pid)}/continuity`, body);
  updateContinuity = (pid: string, id: string, body: { category?: P.ContinuityCategory; text?: string; imageUrl?: string; expectedVersion?: number }) =>
    this.request<P.ContinuityNote>("PATCH", `${this.p(pid)}/continuity/${id}`, body);
  dailyReport = (pid: string, dayId: string) => this.request<P.DailyReport>("GET", `${this.p(pid)}/shooting-days/${dayId}/daily-report`);
  dailyReportCsvUrl = (pid: string, dayId: string) => `${this.p(pid)}/shooting-days/${dayId}/daily-report.csv`;
  saveDailyReport = (pid: string, dayId: string, body: P.DailyReportInput) => this.request<P.DailyReport>("PUT", `${this.p(pid)}/shooting-days/${dayId}/daily-report`, body);
  progress = (pid: string, scheduleId: string) => this.request<P.ProductionProgress>("GET", `${this.p(pid)}/schedules/${scheduleId}/progress`);

  // ---- Post Studio ----
  postOverview = (pid: string) => this.request<P.PostOverview>("GET", `${this.p(pid)}/post/overview`);
  mediaAssets = (pid: string, q?: { kind?: P.MediaKind; takeId?: string }) => this.request<P.MediaAsset[]>("GET", `${this.p(pid)}/media-assets`, undefined, q);
  createMedia = (pid: string, body: Partial<Omit<P.MediaAsset, "id" | "version" | "takeLabel" | "shotNumber">> & { expectedVersion?: number }) =>
    this.request<P.MediaAsset>("POST", `${this.p(pid)}/media-assets`, body);
  updateMedia = (pid: string, id: string, body: Partial<Omit<P.MediaAsset, "id" | "version" | "takeLabel" | "shotNumber">> & { expectedVersion?: number }) =>
    this.request<P.MediaAsset>("PATCH", `${this.p(pid)}/media-assets/${id}`, body);
  ingestManifest = (pid: string, entries: P.ManifestEntry[]) => this.request<P.ManifestIngestResult>("POST", `${this.p(pid)}/media-assets/manifest`, { entries });
  reviewNotes = (pid: string, q?: { assetId?: string; sequenceId?: string }) => this.request<P.ReviewNote[]>("GET", `${this.p(pid)}/review-notes`, undefined, q);
  addReviewNote = (pid: string, body: { assetId?: string; sequenceId?: string; inFrame?: number; outFrame?: number; text: string; category?: string }) =>
    this.request<P.ReviewNote>("POST", `${this.p(pid)}/review-notes`, body);
  updateReviewNote = (pid: string, id: string, body: { text?: string; category?: string; status?: P.ReviewNote["status"]; inFrame?: number; outFrame?: number; expectedVersion?: number }) =>
    this.request<P.ReviewNote>("PATCH", `${this.p(pid)}/review-notes/${id}`, body);
  postTasks = (pid: string) => this.request<P.PostTask[]>("GET", `${this.p(pid)}/post-tasks`);
  addPostTask = (pid: string, body: Partial<Omit<P.PostTask, "id" | "version" | "overdue" | "sceneNumber" | "shotNumber">>) => this.request<P.PostTask>("POST", `${this.p(pid)}/post-tasks`, body);
  updatePostTask = (pid: string, id: string, body: Partial<Omit<P.PostTask, "id" | "version" | "overdue" | "sceneNumber" | "shotNumber">> & { expectedVersion?: number }) =>
    this.request<P.PostTask>("PATCH", `${this.p(pid)}/post-tasks/${id}`, body);
  deliverables = (pid: string) => this.request<P.Deliverable[]>("GET", `${this.p(pid)}/deliverables`);
  addDeliverable = (pid: string, body: Partial<Omit<P.Deliverable, "id" | "version">>) => this.request<P.Deliverable>("POST", `${this.p(pid)}/deliverables`, body);
  updateDeliverable = (pid: string, id: string, body: Partial<Omit<P.Deliverable, "id" | "version">> & { expectedVersion?: number }) =>
    this.request<P.Deliverable>("PATCH", `${this.p(pid)}/deliverables/${id}`, body);
  rights = (pid: string) => this.request<P.RightsRecord[]>("GET", `${this.p(pid)}/rights`);
  addRights = (pid: string, body: Partial<Omit<P.RightsRecord, "id" | "version" | "alert">>) => this.request<P.RightsRecord>("POST", `${this.p(pid)}/rights`, body);
  updateRights = (pid: string, id: string, body: Partial<Omit<P.RightsRecord, "id" | "version" | "alert">> & { expectedVersion?: number }) =>
    this.request<P.RightsRecord>("PATCH", `${this.p(pid)}/rights/${id}`, body);
  traceScene = (pid: string, sceneId: string) => this.request<P.SceneTrace>("GET", `${this.p(pid)}/scenes/${sceneId}/trace`);

  /** Downloads a CSV or text endpoint with auth headers (plain links cannot carry X-FilmOS-User). */
  download = async (path: string, fileName: string) => {
    const res = await fetch(this.url(path), { headers: this.authHeaders() });
    if (!res.ok) throw await this.parseError(res);
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    a.click();
    URL.revokeObjectURL(url);
  };
}
