// DTOs for the production products. Mirrors backend/src/FilmOS.Application/Production/*.cs (camelCase JSON, enums as strings).
import type { Guid, ScriptBlock, Visibility } from "./types";

// ---------- Screenwriter ----------
export interface DraftScene { sceneId: Guid; heading: string; blocks: ScriptBlock[]; synopsis?: string | null }
export interface ScriptDraft {
  id: Guid; authorId: Guid; authorName: string | null; visibility: Visibility; title: string; titlePage: Record<string, string>;
  baseRevisionId: Guid | null; scenes: DraftScene[]; version: number; updatedAt: string; isMine: boolean; pageEighths: number;
}
export type ScriptChangeKind = "new" | "modified" | "moved" | "modified_and_moved" | "unchanged" | "retired";
export interface ScriptChange { sceneId: Guid; heading: string; change: ScriptChangeKind; oldOrdinal: number | null; newOrdinal: number | null }
export interface PublishResult { revisionId: Guid; label: string; changes: ScriptChange[]; draft: ScriptDraft }

// ---------- Director's Studio ----------
export type ShotStatus = "Planned" | "Approved" | "Scheduled" | "Shot" | "Omitted";
export interface StoryboardFrame { id: Guid; caption: string; imageUrl?: string | null; durationSeconds?: number | null }
export interface Shot {
  id: Guid; sceneId: Guid; sceneNumber: string | null; sceneHeading: string | null; number: string; ordinal: number; description: string; size: string | null;
  angle: string | null; movement: string | null; lens: string | null; purpose: string | null; subjects: string[]; estimatedSetupMinutes: number | null;
  estimatedDurationSeconds: number | null; status: ShotStatus; notes: string | null; frames: StoryboardFrame[]; takeCount: number; circledTakes: number; version: number;
}
export interface ShotInput {
  sceneId?: Guid; number?: string; description?: string; size?: string; angle?: string; movement?: string; lens?: string; purpose?: string;
  subjects?: string[]; estimatedSetupMinutes?: number; estimatedDurationSeconds?: number; status?: ShotStatus; notes?: string; frames?: StoryboardFrame[];
  expectedVersion?: number;
}
export interface SceneCoverage {
  sceneId: Guid; sceneNumber: string | null; title: string; heading: string | null; pageEighths: number; shotCount: number; approvedShots: number;
  setupMinutes: number; storyboardFrames: number; takes: number; circledTakes: number; retired: boolean;
}

// ---------- PreCut ----------
export type TrackKind = "Picture" | "Insert" | "Dialogue" | "Music" | "Effects" | "Atmosphere" | "Markers" | "Emotion";
export interface TrackDef { id: string; kind: TrackKind; name: string; muted: boolean; hidden: boolean }
export interface SequenceSummary {
  id: Guid; name: string; description: string | null; narrativeVersionId: Guid | null; parentId: Guid | null;
  frameRate: { numerator: number; denominator: number; fps: number }; state: "Draft" | "Locked" | "Archived"; pictureFrames: number; pictureSeconds: number;
  clipCount: number; version: number; updatedAt: string;
}
export interface Clip {
  id: Guid; trackId: string; startFrame: number; durationFrames: number; sourceInFrame: number; sourceObjectId: Guid | null; sourceType: string | null;
  sourceTitle: string | null; sourceSubtitle: string | null; label: string; text: string | null; intensity: number | null; transitionIn: string | null;
  intendedOffsetFrames: number | null; muted: boolean; placeholder: boolean; frames: StoryboardFrame[]; version: number;
}
export interface SequenceIssue { severity: string; code: string; message: string; trackId: string | null; clipId: Guid | null }
export interface SequenceDetail { sequence: SequenceSummary; tracks: TrackDef[]; clips: Clip[]; issues: SequenceIssue[] }
export interface ClipInput {
  trackId?: string; startFrame?: number; durationFrames?: number; sourceInFrame?: number; sourceObjectId?: Guid; label?: string; text?: string;
  intensity?: number; transitionIn?: string; intendedOffsetFrames?: number; muted?: boolean; placeholder?: boolean; ripple?: boolean; clearSource?: boolean;
  expectedVersion?: number;
}
export interface CutCompareEntry { sourceObjectId: Guid | null; label: string; framesA: number | null; framesB: number | null; orderA: number | null; orderB: number | null }
export interface SequenceComparison { a: SequenceSummary; b: SequenceSummary; deltaSeconds: number; picture: CutCompareEntry[] }
export interface OtioExport { fileName: string; otio: string; warnings: string[] }

// ---------- Production Planner ----------
export type ResourceCategory = "Cast" | "Crew" | "Extra" | "Location" | "Prop" | "Wardrobe" | "Vehicle" | "Equipment" | "Animal" | "Vfx" | "Stunt" | "Other";
export type ResourceStatus = "Proposed" | "Confirmed" | "Released";
export interface Resource {
  id: Guid; category: ResourceCategory; name: string; department: string | null; role: string | null; characterId: Guid | null; characterName: string | null;
  contact: string | null; address: string | null; unit: string | null; rate: number | null; currency: string | null; status: ResourceStatus; notes: string | null;
  restrictedVisible: boolean; version: number;
}
export interface ResourceInput {
  category?: ResourceCategory; name?: string; department?: string; role?: string; characterId?: Guid; contact?: string; address?: string; unit?: string;
  rate?: number; currency?: string; status?: ResourceStatus; notes?: string; clearRate?: boolean; expectedVersion?: number;
}
export type ReviewState = "Proposed" | "Confirmed" | "Rejected";
export interface Allocation { id: Guid; resourceId: Guid; resourceName: string; quantity: number; notes: string | null }
export interface Requirement {
  id: Guid; sceneId: Guid | null; sceneNumber: string | null; sceneTitle: string | null; shotId: Guid | null; category: ResourceCategory; name: string; quantity: number;
  notes: string | null; reviewState: ReviewState; origin: string; allocations: Allocation[]; version: number;
}
export interface RequirementInput { sceneId?: Guid; shotId?: Guid; category?: ResourceCategory; name?: string; quantity?: number; notes?: string; reviewState?: ReviewState; expectedVersion?: number }
export interface Availability { id: Guid; resourceId: Guid; startDate: string; endDate: string; status: "Available" | "Tentative" | "Unavailable"; reason: string | null }
export interface BreakdownScene {
  sceneId: Guid; sceneNumber: string | null; title: string; heading: string | null; setting: string | null; timeOfDay: string | null; summary: string | null;
  pageEighths: number; pages: string; characters: string[]; requirements: Requirement[]; retired: boolean;
}
export interface SuggestResult { proposed: number; requirements: Requirement[] }

export interface ScheduleSummary {
  id: Guid; label: string; state: "Draft" | "Locked" | "Archived"; parentId: Guid | null; notes: string | null; workdayMinutes: number; dayCount: number;
  firstDate: string | null; lastDate: string | null; scheduledScenes: number; totalScenes: number; version: number; updatedAt: string;
}
export type WorkStatus = "Scheduled" | "Completed" | "Partial" | "NotShot";
export interface Strip {
  workId: Guid; sceneId: Guid; sceneNumber: string | null; title: string; heading: string | null; setting: string | null; timeOfDay: string | null;
  storyLocation: string | null; pageEighths: number; pages: string; estimatedMinutes: number | null; cast: number[]; locationResourceId: Guid | null;
  location: string | null; status: WorkStatus; note: string | null; sceneRetired: boolean; version: number;
}
export interface UnscheduledScene { sceneId: Guid; sceneNumber: string | null; title: string; heading: string | null; setting: string | null; timeOfDay: string | null; pageEighths: number; pages: string; cast: number[] }
export interface ShootingDay {
  id: Guid; dayNumber: number; date: string; unit: string; callTime: string | null; wrapTime: string | null; notes: string | null; sunrise: string | null;
  sunset: string | null; weatherForecast: string | null; strips: Strip[]; pageEighths: number; pages: string; estimatedMinutes: number; windowMinutes: number;
  locations: number; hasReport: boolean; latestCallSheet: number; version: number;
}
export interface CastIndexEntry { number: number; characterId: Guid; character: string; resourceId: Guid | null; performer: string | null; scenes: number }
export interface ScheduleIssue { severity: "error" | "warning" | "info"; code: string; message: string; dayId: Guid | null; workId: Guid | null; sceneId: Guid | null; resourceId: Guid | null }
export interface Stripboard { schedule: ScheduleSummary; days: ShootingDay[]; unscheduled: UnscheduledScene[]; cast: CastIndexEntry[]; issues: ScheduleIssue[] }
export interface DayInput { date?: string; unit?: string; callTime?: string; wrapTime?: string; notes?: string; sunrise?: string; sunset?: string; weatherForecast?: string; expectedVersion?: number }

export interface CallSheetScene { sceneNumber: string | null; heading: string; synopsis: string | null; pages: string; cast: number[]; location: string | null; address: string | null; timeOfDay: string | null }
export interface CallSheet {
  dayId: Guid; project: string; schedule: string; dayNumber: number; totalDays: number; date: string; unit: string; callTime: string | null; wrapTime: string | null;
  sunrise: string | null; sunset: string | null; weather: string | null; notes: string | null; scenes: CallSheetScene[];
  cast: { number: number; character: string; performer: string | null; call: string }[];
  crew: { department: string; role: string | null; name: string; call: string }[];
  requirements: Record<string, string[]>; locations: string[]; advance: CallSheetScene[]; totalPages: string; warnings: string[];
}
export interface CallSheetRevision { id: Guid; shootingDayId: Guid; revisionNumber: number; status: "Draft" | "Issued" | "Superseded"; issuedAt: string | null; issuedBy: string | null; notes: string | null; sheet: CallSheet }

// ---------- Budget Manager ----------
export interface BudgetTotals {
  subtotal: number; contingency: number; total: number; aboveTheLine: number; belowTheLine: number; committed: number; actual: number; forecast: number;
  unknownLines: number; complete: boolean;
}
export interface BudgetSummary {
  id: Guid; name: string; kind: "Baseline" | "Scenario"; parentBudgetId: Guid | null; status: "Draft" | "Approved" | "Locked"; currency: string;
  contingencyPercent: number; scheduleVersionId: Guid | null; assumptions: string[]; notes: string | null; approvedAt: string | null; totals: BudgetTotals;
  lineCount: number; version: number;
}
export interface BudgetLine {
  id: Guid; accountCode: string; department: string; description: string; quantity: number; unit: string; unitRate: number | null; fringePercent: number;
  adjustments: number; estimate: number | null; committed: number; actual: number; variance: number | null; forecast: number; source: string | null;
  resourceId: Guid | null; resourceName: string | null; sceneId: Guid | null; notes: string | null; aboveTheLine: boolean; ordinal: number; version: number;
}
export interface DepartmentTotal { department: string; aboveTheLine: boolean; estimate: number; committed: number; actual: number; variance: number; forecast: number; unknownLines: number; lines: number }
export interface CostEntry {
  id: Guid; budgetLineId: Guid; accountCode: string; lineDescription: string; kind: "Commitment" | "Actual"; vendor: string; description: string | null;
  amount: number; date: string; status: "Pending" | "Approved" | "Paid" | "Void"; reference: string | null; version: number;
}
export interface BudgetReport { budget: BudgetSummary; departments: DepartmentTotal[]; lines: BudgetLine[]; costs: CostEntry[]; warnings: string[] }
export interface BudgetLineInput {
  accountCode?: string; department?: string; description?: string; quantity?: number; unit?: string; unitRate?: number; fringePercent?: number;
  adjustments?: number; source?: string; resourceId?: Guid; sceneId?: Guid; notes?: string; aboveTheLine?: boolean; clearRate?: boolean; expectedVersion?: number;
}
export interface CostInput { budgetLineId?: Guid; kind?: "Commitment" | "Actual"; vendor?: string; description?: string; amount?: number; date?: string; status?: CostEntry["status"]; reference?: string; expectedVersion?: number }
export interface DerivedChange { lineId: Guid; accountCode: string; description: string; oldQuantity: number; newQuantity: number; basis: string }
export interface DeriveResult { applied: boolean; changes: DerivedChange[]; notes: string[] }
export interface BudgetComparison {
  a: BudgetSummary; b: BudgetSummary; totalDelta: number | null; comparable: boolean;
  nonComparableReason?: "currency_mismatch" | "unknown_rates" | null;
  departments: { department: string; estimateA: number; estimateB: number; delta: number | null }[];
  lines: { accountCode: string; description: string; department: string; estimateA: number | null; estimateB: number | null; delta: number | null; change: "same" | "changed" | "added" | "removed" }[];
}

// ---------- Set Operations ----------
export type TakeStatus = "Circled" | "Good" | "NoGood" | "Incomplete" | "Wild";
export interface Take {
  id: Guid; shotId: Guid; shotNumber: string; sceneId: Guid; sceneNumber: string | null; shootingDayId: Guid | null; dayNumber: number | null; slate: string;
  takeNumber: number; camera: string; cameraRoll: string | null; soundRoll: string | null; recordedAt: string | null; durationSeconds: number | null;
  status: TakeStatus; notes: string | null; mediaCount: number; version: number;
}
export interface TakeInput {
  shotId?: Guid; shootingDayId?: Guid; slate?: string; takeNumber?: number; camera?: string; cameraRoll?: string; soundRoll?: string; recordedAt?: string;
  durationSeconds?: number; status?: TakeStatus; notes?: string; expectedVersion?: number;
}
export type ContinuityCategory = "Wardrobe" | "Props" | "HairMakeup" | "Blocking" | "Dialogue" | "Set" | "Lighting" | "Other";
export interface ContinuityNote { id: Guid; sceneId: Guid; sceneNumber: string | null; shotId: Guid | null; takeId: Guid | null; category: ContinuityCategory; text: string; imageUrl: string | null; author: string | null; createdAt: string; version: number }
export interface DailyReportStrip { workId: Guid; sceneId: Guid; sceneNumber: string | null; heading: string | null; pages: string; pageEighths: number; status: WorkStatus; takes: number; setups: number; circled: number }
export interface DailyReport {
  shootingDayId: Guid; dayNumber: number; date: string; unit: string; scheduledCall: string | null; scheduledWrap: string | null; reportId: Guid | null;
  actualCall: string | null; firstShot: string | null; lunchStart: string | null; wrap: string | null; weather: string | null; notes: string | null;
  incidents: string | null; status: "NotStarted" | "Draft" | "Submitted"; submittedBy: string | null; strips: DailyReportStrip[]; scheduledPages: string;
  completedPages: string; scenesCompleted: number; scenesScheduled: number; setups: number; takes: number; circled: number; recordedSeconds: number;
  takeLog: Take[]; continuity: ContinuityNote[]; variances: string[]; version: number | null;
}
export interface DailyReportInput { actualCall?: string; firstShot?: string; lunchStart?: string; wrap?: string; weather?: string; notes?: string; incidents?: string; submit?: boolean; expectedVersion?: number }
export interface ProgressDay { dayId: Guid; dayNumber: number; date: string; plannedEighths: number; completedEighths: number; scenesPlanned: number; scenesCompleted: number; takes: number; setups: number; reported: boolean }
export interface ProductionProgress {
  scheduleId: Guid; schedule: string; days: ProgressDay[]; totalEighths: number; completedEighths: number; totalScenes: number; completedScenes: number;
  totalTakes: number; circledTakes: number; pagesLabel: string; completedLabel: string;
}

// ---------- Post Studio ----------
export type MediaKind = "CameraOriginal" | "Proxy" | "Audio" | "Vfx" | "Graphics" | "Music" | "EditExport" | "Master";
export interface MediaAsset {
  id: Guid; kind: MediaKind; name: string; uri: string; checksum: string | null; codec: string | null; resolution: string | null; frameRate: string | null;
  durationFrames: number | null; sizeBytes: number | null; proxyOfId: Guid | null; takeId: Guid | null; takeLabel: string | null; shotId: Guid | null;
  shotNumber: string | null; assetVersion: number; status: "Registered" | "Verified" | "Missing" | "Archived"; version: number;
}
export interface ManifestEntry { name: string; uri: string; kind?: MediaKind; checksum?: string; codec?: string; resolution?: string; frameRate?: string; durationFrames?: number; sizeBytes?: number; slate?: string; take?: number; camera?: string }
export interface ManifestIngestResult { created: number; linkedToTakes: number; duplicates: number; unmatched: string[] }
export interface ReviewNote { id: Guid; assetId: Guid | null; assetName: string | null; sequenceId: Guid | null; sequenceName: string | null; inFrame: number | null; outFrame: number | null; text: string; category: string | null; status: "Open" | "Addressed" | "Closed"; author: string | null; createdAt: string; version: number }
export type PostTaskKind = "Edit" | "Vfx" | "Sound" | "Music" | "Color" | "Titles" | "Delivery" | "Other";
export type PostTaskStatus = "NotStarted" | "InProgress" | "InReview" | "Approved" | "Blocked";
export interface PostTask { id: Guid; kind: PostTaskKind; title: string; status: PostTaskStatus; assignee: string | null; dueDate: string | null; sceneId: Guid | null; sceneNumber: string | null; shotId: Guid | null; shotNumber: string | null; assetId: Guid | null; notes: string | null; overdue: boolean; version: number }
export type DeliverableStatus = "Planned" | "InProgress" | "Delivered" | "Accepted" | "Rejected";
export interface Deliverable { id: Guid; name: string; format: string; resolution: string | null; audioConfig: string | null; language: string | null; versionLabel: string | null; destination: string | null; status: DeliverableStatus; checksum: string | null; assetId: Guid | null; dueDate: string | null; approvedBy: string | null; notes: string | null; version: number }
export type RightsStatus = "Requested" | "Negotiating" | "Cleared" | "Denied" | "Expired";
export interface RightsRecord { id: Guid; item: string; kind: string; licensor: string | null; territory: string | null; media: string | null; termStart: string | null; termEnd: string | null; status: RightsStatus; fee: number | null; evidenceUri: string | null; notes: string | null; alert: string | null; version: number }
export interface PostOverview {
  tasksByStatus: Record<string, number>; tasksByKind: Record<string, number>; overdueTasks: number; deliverablesByStatus: Record<string, number>;
  openNotes: number; mediaAssets: number; unlinkedCameraOriginals: number; rightsAlerts: number; alerts: string[];
}
export interface SceneTrace {
  sceneId: Guid; sceneNumber: string | null; title: string; heading: string | null; status: string; revisions: number;
  shots: { shot: Shot; takes: { take: Take; media: MediaAsset[] }[] }[];
  schedule: { schedule: string; dayNumber: number; date: string; status: WorkStatus }[];
  clips: { sequenceId: Guid; sequence: string; label: string; trackId: string; startFrame: number; durationFrames: number; placeholder: boolean }[];
  requirements: number; gaps: string[];
}
