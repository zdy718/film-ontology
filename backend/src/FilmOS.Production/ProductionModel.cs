using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;

namespace FilmOS.Production;

/// <summary>Project-scoped record that is not itself a relation endpoint (no registry row).</summary>
public abstract class ProjectRecord : IVersioned, ITimestamped
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

// =====================================================================================================================
// Screenwriter (spec §10): a continuously saved draft, published as immutable screenplay revisions.
// =====================================================================================================================

/// <summary>A writer's working copy. Private until shared; publishing never happens implicitly (INT-06).</summary>
public sealed class ScriptDraft : ProjectRecord
{
    public Guid AuthorId { get; set; }
    public Visibility Visibility { get; set; } = Visibility.Private;
    public string Title { get; set; } = "Untitled";
    public Dictionary<string, string> TitlePage { get; set; } = [];
    /// <summary>The published revision this draft started from (or was last published as).</summary>
    public Guid? BaseRevisionId { get; set; }
    public List<DraftScene> Scenes { get; set; } = [];
}

/// <summary>A scene inside a draft. <see cref="SceneId"/> is stable; new scenes are registered on publish.</summary>
public sealed record DraftScene(Guid SceneId, string Heading, List<ScriptBlock> Blocks, string? Synopsis = null);

// =====================================================================================================================
// Director's Studio (spec §15 Shot): coverage plans and storyboards.
// =====================================================================================================================

public enum ShotStatus { Planned, Approved, Scheduled, Shot, Omitted }

public sealed class Shot : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.Shot;
    public Guid SceneId { get; set; }
    /// <summary>Display label such as "12A". Not identity.</summary>
    public string Number { get; set; } = "";
    public int Ordinal { get; set; }
    public string Description { get; set; } = "";
    /// <summary>Framing: EWS, WS, MWS, MS, MCU, CU, ECU, INSERT, OTS, POV, TWO.</summary>
    public string? Size { get; set; }
    public string? Angle { get; set; }
    public string? Movement { get; set; }
    public string? Lens { get; set; }
    /// <summary>master, coverage, insert, cutaway, establishing.</summary>
    public string? Purpose { get; set; }
    public List<string> Subjects { get; set; } = [];
    public int? EstimatedSetupMinutes { get; set; }
    public int? EstimatedDurationSeconds { get; set; }
    public ShotStatus Status { get; set; } = ShotStatus.Planned;
    public string? Notes { get; set; }
    public List<StoryboardFrame> Frames { get; set; } = [];
}

/// <summary>A storyboard panel. Missing imagery falls back to the caption (spec §8 preview).</summary>
public sealed record StoryboardFrame(string Id, string Caption, string? ImageUrl = null, int? DurationSeconds = null);

// =====================================================================================================================
// PreCut (spec §8): conceptual editorial sequences with timed placeholder clips. Times are integer frames.
// =====================================================================================================================

public enum TrackKind { Picture, Insert, Dialogue, Music, Effects, Atmosphere, Markers, Emotion }

public sealed record TrackDef(string Id, TrackKind Kind, string Name, bool Muted = false, bool Hidden = false);

public enum SequenceState { Draft, Locked, Archived }

public sealed class EditorialSequence : ProjectRecord
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid? NarrativeVersionId { get; set; }
    public Guid? ParentId { get; set; }
    public int FrameRateNumerator { get; set; } = 24;
    public int FrameRateDenominator { get; set; } = 1;
    public SequenceState State { get; set; } = SequenceState.Draft;
    public List<TrackDef> Tracks { get; set; } = [];
}

public sealed class EditorialClip : ProjectRecord
{
    public Guid SequenceId { get; set; }
    public string TrackId { get; set; } = "";
    public long StartFrame { get; set; }
    public long DurationFrames { get; set; }
    public long SourceInFrame { get; set; }
    /// <summary>Scene or shot this clip stands in for. A repeated scene is another clip, not another scene.</summary>
    public Guid? SourceObjectId { get; set; }
    public string? SourceType { get; set; }
    public string Label { get; set; } = "";
    /// <summary>Text for titles, markers, cue descriptions; numeric intensity for emotion overlay.</summary>
    public string? Text { get; set; }
    public int? Intensity { get; set; }
    public string? TransitionIn { get; set; }
    /// <summary>Conceptual J/L-cut offset in frames; not rendered without suitable media (spec §8).</summary>
    public int? IntendedOffsetFrames { get; set; }
    public bool Muted { get; set; }
    public bool Placeholder { get; set; } = true;
}

// =====================================================================================================================
// Production Planner (spec §11, §15, §20): requirements, resources, availability, schedules, call sheets.
// =====================================================================================================================

public enum ResourceCategory { Cast, Crew, Extra, Location, Prop, Wardrobe, Vehicle, Equipment, Animal, Vfx, Stunt, Other }

public enum ResourceStatus { Proposed, Confirmed, Released }

public sealed class Resource : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.Resource;
    public ResourceCategory Category { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Department (crew) or role description (cast).</summary>
    public string? Department { get; set; }
    public string? Role { get; set; }
    public Guid? CharacterId { get; set; }
    /// <summary>Restricted: shown to editors and owners only (spec §15 ownership).</summary>
    public string? Contact { get; set; }
    public string? Address { get; set; }
    public string? Unit { get; set; }
    /// <summary>Restricted. Null means unknown, never zero (spec §21).</summary>
    public decimal? Rate { get; set; }
    public string? Currency { get; set; }
    public ResourceStatus Status { get; set; } = ResourceStatus.Proposed;
    public string? Notes { get; set; }
}

public enum ReviewState { Proposed, Confirmed, Rejected }

public sealed class Requirement : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.Requirement;
    public Guid? SceneId { get; set; }
    public Guid? ShotId { get; set; }
    public ResourceCategory Category { get; set; }
    public string Name { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public string? Notes { get; set; }
    public ReviewState ReviewState { get; set; } = ReviewState.Proposed;
    public Origin Origin { get; set; } = Origin.User;
}

/// <summary>An actual assignment of a resource to a requirement (requirements describe needs).</summary>
public sealed class Allocation : ProjectRecord
{
    public Guid RequirementId { get; set; }
    public Guid ResourceId { get; set; }
    public int Quantity { get; set; } = 1;
    public string? Notes { get; set; }
}

public enum AvailabilityStatus { Available, Tentative, Unavailable }

public sealed class Availability : ProjectRecord
{
    public Guid ResourceId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public AvailabilityStatus Status { get; set; }
    /// <summary>Restricted: planners see the status, not the personal reason.</summary>
    public string? Reason { get; set; }
}

public enum ScheduleState { Draft, Locked, Archived }

public sealed class ScheduleVersion : ProjectRecord
{
    public string Label { get; set; } = "";
    public ScheduleState State { get; set; } = ScheduleState.Draft;
    public Guid? ParentId { get; set; }
    public string? Notes { get; set; }
    /// <summary>Default working window for overload checks, in minutes (configurable, not a labor rule).</summary>
    public int WorkdayMinutes { get; set; } = 720;
}

public sealed class ShootingDay : ProjectRecord
{
    public Guid ScheduleVersionId { get; set; }
    public int DayNumber { get; set; }
    public DateOnly Date { get; set; }
    public string Unit { get; set; } = "Main";
    public TimeOnly? CallTime { get; set; }
    public TimeOnly? WrapTime { get; set; }
    public string? Notes { get; set; }
    public string? Sunrise { get; set; }
    public string? Sunset { get; set; }
    public string? WeatherForecast { get; set; }
}

public enum WorkStatus { Scheduled, Completed, Partial, NotShot }

public sealed class ScheduledWork : ProjectRecord
{
    public Guid ScheduleVersionId { get; set; }
    public Guid ShootingDayId { get; set; }
    public Guid SceneId { get; set; }
    public string OrderKey { get; set; } = "";
    public int? EstimatedMinutes { get; set; }
    public Guid? LocationResourceId { get; set; }
    public WorkStatus Status { get; set; } = WorkStatus.Scheduled;
    public string? Note { get; set; }
}

public enum CallSheetStatus { Draft, Issued, Superseded }

public sealed class CallSheetRevision : ProjectRecord
{
    public Guid ShootingDayId { get; set; }
    public int RevisionNumber { get; set; }
    public CallSheetStatus Status { get; set; } = CallSheetStatus.Draft;
    public DateTimeOffset? IssuedAt { get; set; }
    public Guid? IssuedBy { get; set; }
    public string? Notes { get; set; }
    /// <summary>Immutable generated snapshot (JSON) of what was issued.</summary>
    public string Snapshot { get; set; } = "{}";
}

// =====================================================================================================================
// Budget Manager (spec §21): estimates, baselines, commitments and actuals; scenarios never alter the baseline.
// =====================================================================================================================

public enum BudgetKind { Baseline, Scenario }

public enum BudgetStatus { Draft, Approved, Locked }

public sealed class Budget : ProjectRecord
{
    public string Name { get; set; } = "";
    public BudgetKind Kind { get; set; } = BudgetKind.Baseline;
    public Guid? ParentBudgetId { get; set; }
    public BudgetStatus Status { get; set; } = BudgetStatus.Draft;
    /// <summary>ISO 4217 code. A budget has one currency; foreign-currency lines need an explicit rate.</summary>
    public string Currency { get; set; } = "USD";
    public decimal ContingencyPercent { get; set; } = 10m;
    public Guid? ScheduleVersionId { get; set; }
    public List<string> Assumptions { get; set; } = [];
    public string? Notes { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
}

public sealed class BudgetLine : ProjectRecord
{
    public Guid BudgetId { get; set; }
    public string AccountCode { get; set; } = "";
    public string Department { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; } = 1m;
    public string Unit { get; set; } = "flat";
    /// <summary>Null means unknown: the total becomes incomplete instead of silently lower (spec §21).</summary>
    public decimal? UnitRate { get; set; }
    /// <summary>Fringe, tax or fee assumption as a percentage of the base amount.</summary>
    public decimal FringePercent { get; set; }
    public decimal Adjustments { get; set; }
    public string? Source { get; set; }
    public Guid? ResourceId { get; set; }
    public Guid? SceneId { get; set; }
    public string? Notes { get; set; }
    public int Ordinal { get; set; }
    /// <summary>Atomic flag: whether the line is above the line (creative/talent).</summary>
    public bool AboveTheLine { get; set; }
}

public enum CostKind { Commitment, Actual }

public enum CostStatus { Pending, Approved, Paid, Void }

public sealed class CostEntry : ProjectRecord
{
    public Guid BudgetId { get; set; }
    public Guid BudgetLineId { get; set; }
    public CostKind Kind { get; set; }
    public string Vendor { get; set; } = "";
    public string? Description { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public CostStatus Status { get; set; } = CostStatus.Pending;
    public string? Reference { get; set; }
    public Guid? RecordedBy { get; set; }
}

// =====================================================================================================================
// Set Operations (spec §12): production reality: takes, continuity, daily reports.
// =====================================================================================================================

public enum DailyReportStatus { Draft, Submitted }

public sealed class DailyReport : ProjectRecord
{
    public Guid ShootingDayId { get; set; }
    public TimeOnly? ActualCall { get; set; }
    public TimeOnly? FirstShot { get; set; }
    public TimeOnly? LunchStart { get; set; }
    public TimeOnly? Wrap { get; set; }
    public string? Weather { get; set; }
    public string? Notes { get; set; }
    public string? Incidents { get; set; }
    public DailyReportStatus Status { get; set; } = DailyReportStatus.Draft;
    public Guid? SubmittedBy { get; set; }
}

public enum TakeStatus { Circled, Good, NoGood, Incomplete, Wild }

public sealed class Take : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.Take;
    public Guid ShotId { get; set; }
    public Guid SceneId { get; set; }
    public Guid? ShootingDayId { get; set; }
    public string Slate { get; set; } = "";
    public int TakeNumber { get; set; }
    public string Camera { get; set; } = "A";
    public string? CameraRoll { get; set; }
    public string? SoundRoll { get; set; }
    public TimeOnly? RecordedAt { get; set; }
    public int? DurationSeconds { get; set; }
    public TakeStatus Status { get; set; } = TakeStatus.Good;
    public string? Notes { get; set; }
}

public enum ContinuityCategory { Wardrobe, Props, HairMakeup, Blocking, Dialogue, Set, Lighting, Other }

public sealed class ContinuityNote : ProjectRecord
{
    public Guid SceneId { get; set; }
    public Guid? ShotId { get; set; }
    public Guid? TakeId { get; set; }
    public ContinuityCategory Category { get; set; }
    public string Text { get; set; } = "";
    public string? ImageUrl { get; set; }
    public Guid? AuthorId { get; set; }
}

// =====================================================================================================================
// Post Studio (spec §12): media references, review notes, post tasks, deliverables and rights records.
// =====================================================================================================================

public enum MediaKind { CameraOriginal, Proxy, Audio, Vfx, Graphics, Music, EditExport, Master }

public enum MediaStatus { Registered, Verified, Missing, Archived }

/// <summary>A reference to media stored elsewhere; Film OS does not store camera originals (spec §12).</summary>
public sealed class MediaAsset : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.MediaAsset;
    public MediaKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string Uri { get; set; } = "";
    public string? Checksum { get; set; }
    public string? Codec { get; set; }
    public string? Resolution { get; set; }
    public string? FrameRate { get; set; }
    public long? DurationFrames { get; set; }
    public long? SizeBytes { get; set; }
    public Guid? ProxyOfId { get; set; }
    public Guid? TakeId { get; set; }
    public Guid? ShotId { get; set; }
    public int AssetVersion { get; set; } = 1;
    public MediaStatus Status { get; set; } = MediaStatus.Registered;
}

public enum ReviewNoteStatus { Open, Addressed, Closed }

public sealed class ReviewNote : ProjectRecord
{
    public Guid? AssetId { get; set; }
    public Guid? SequenceId { get; set; }
    public long? InFrame { get; set; }
    public long? OutFrame { get; set; }
    public string Text { get; set; } = "";
    public string? Category { get; set; }
    public ReviewNoteStatus Status { get; set; } = ReviewNoteStatus.Open;
    public Guid? AuthorId { get; set; }
}

public enum PostTaskKind { Edit, Vfx, Sound, Music, Color, Titles, Delivery, Other }

public enum PostTaskStatus { NotStarted, InProgress, InReview, Approved, Blocked }

public sealed class PostTask : ProjectRecord
{
    public PostTaskKind Kind { get; set; }
    public string Title { get; set; } = "";
    public PostTaskStatus Status { get; set; } = PostTaskStatus.NotStarted;
    public string? Assignee { get; set; }
    public DateOnly? DueDate { get; set; }
    public Guid? SceneId { get; set; }
    public Guid? ShotId { get; set; }
    public Guid? AssetId { get; set; }
    public string? Notes { get; set; }
}

public enum DeliverableStatus { Planned, InProgress, Delivered, Accepted, Rejected }

public sealed class Deliverable : ProjectRecord
{
    public string Name { get; set; } = "";
    public string Format { get; set; } = "";
    public string? Resolution { get; set; }
    public string? AudioConfig { get; set; }
    public string? Language { get; set; }
    public string? VersionLabel { get; set; }
    public string? Destination { get; set; }
    public DeliverableStatus Status { get; set; } = DeliverableStatus.Planned;
    public string? Checksum { get; set; }
    public Guid? AssetId { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? ApprovedBy { get; set; }
    public string? Notes { get; set; }
}

public enum RightsStatus { Requested, Negotiating, Cleared, Denied, Expired }

/// <summary>Rights evidence as a record. It is not a legal clearance guarantee (spec §12).</summary>
public sealed class RightsRecord : ProjectRecord
{
    public string Item { get; set; } = "";
    public string Kind { get; set; } = "";
    public string? Licensor { get; set; }
    public string? Territory { get; set; }
    public string? Media { get; set; }
    public DateOnly? TermStart { get; set; }
    public DateOnly? TermEnd { get; set; }
    public RightsStatus Status { get; set; } = RightsStatus.Requested;
    public decimal? Fee { get; set; }
    public string? EvidenceUri { get; set; }
    public string? Notes { get; set; }
}
