using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Temporal;

namespace FilmOS.Narrative;

public enum IdeaStatus
{
    /// <summary>Captured but not classified: "capture before classify" (spec §2).</summary>
    Inbox,
    /// <summary>Elaborated into another object (a story event, scene, …).</summary>
    Promoted,
    Archived,
}

/// <summary>An unplaced fragment. Valid without a scene, a timeline position or a duration (FR-02).</summary>
public sealed class Idea : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.Idea;
    public string Title { get; set; } = "";
    public string? Body { get; set; }
    /// <summary>Optional hint such as "event", "character", "dialogue" or "theme"; it is not a type change.</summary>
    public string? KindSuggestion { get; set; }
    public IdeaStatus Status { get; set; } = IdeaStatus.Inbox;
    public Visibility Visibility { get; set; } = Visibility.Project;
    public Certainty Certainty { get; set; } = Certainty.Known;
    public string? Color { get; set; }
    public List<string> Tags { get; set; } = [];
    public Guid AuthorId { get; set; }
    /// <summary>Anchor into a treatment or other source text.</summary>
    public string? SourceQuote { get; set; }
}

public enum LifecycleStatus
{
    Draft,
    Reviewed,
    Approved,
    Retired,
}

/// <summary>What happens in the fiction, independent of how or when it is shown (spec §14).</summary>
public sealed class StoryEvent : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.StoryEvent;
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    /// <summary>Fictional time boundaries. Free-form labels allow "the winter before the war".</summary>
    public string? EarliestLabel { get; set; }
    public string? LatestLabel { get; set; }
    public DateTimeOffset? Earliest { get; set; }
    public DateTimeOffset? Latest { get; set; }
    public TimePrecision Precision { get; set; } = TimePrecision.Unknown;
    public Guid? RelativeAnchorEventId { get; set; }
    public Certainty Certainty { get; set; } = Certainty.Known;
    /// <summary>Order key in the chronology view, used only as a display hint; PRECEDES edges are the semantics.</summary>
    public string? ChronologyKey { get; set; }
    public LifecycleStatus Status { get; set; } = LifecycleStatus.Draft;
    public string? Color { get; set; }
}

public enum SceneStatus
{
    /// <summary>A provisional scene card, not yet in a screenplay.</summary>
    Provisional,
    Draft,
    Approved,
    /// <summary>Retired, not deleted, so historical links remain queryable (spec §10).</summary>
    Retired,
}

/// <summary>How an event is dramatized. Stable identity survives reorder and reimport (FR-07).</summary>
public sealed class Scene : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.Scene;
    public string Title { get; set; } = "";
    public string? Summary { get; set; }
    /// <summary>Current heading, e.g. "INT. FACTORY - NIGHT". It is a label, not identity.</summary>
    public string? Heading { get; set; }
    public string? Setting { get; set; }
    public string? LocationName { get; set; }
    public string? TimeOfDay { get; set; }
    /// <summary>Displayed scene number. It is a label only.</summary>
    public string? SceneNumber { get; set; }
    public SceneStatus Status { get; set; } = SceneStatus.Provisional;
    public Guid? LatestRevisionId { get; set; }
    public string? ContentFingerprint { get; set; }
    public int? EstimatedDurationSeconds { get; set; }
    public string? Color { get; set; }
}

public sealed class Character : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.Character;
    public string Name { get; set; } = "";
    public List<string> Aliases { get; set; } = [];
    public string? Description { get; set; }
    public string? Motivation { get; set; }
    public string? Arc { get; set; }
    public LifecycleStatus Status { get; set; } = LifecycleStatus.Draft;
}

public sealed class Sequence : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.Sequence;
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public Guid? ParentId { get; set; }
    public string? Color { get; set; }
}

public enum NarrativeVersionState
{
    Draft,
    /// <summary>Locked: immutable, can be branched but not reordered.</summary>
    Locked,
    Archived,
}

/// <summary>An audience-facing presentation order (spec §6). Many may coexist, e.g. V-A and V-B.</summary>
public sealed class NarrativeVersion : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.NarrativeVersion;
    public string Label { get; set; } = "";
    public string? Description { get; set; }
    public Guid? ParentId { get; set; }
    public NarrativeVersionState State { get; set; } = NarrativeVersionState.Draft;
    public Guid AuthorId { get; set; }
    public Visibility Visibility { get; set; } = Visibility.Project;
}

/// <summary>An occurrence in a presentation. A repeated scene yields another item, not another scene (spec §8).</summary>
public sealed class NarrativeItem : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.NarrativeItem;
    public Guid NarrativeVersionId { get; set; }
    public string OrderKey { get; set; } = "";
    public Guid? SceneId { get; set; }
    public Guid? EventId { get; set; }
    public Guid? IdeaId { get; set; }
    /// <summary>Label for a provisional item or occurrence-specific framing, e.g. "S3 teaser".</summary>
    public string? Label { get; set; }
    public Guid? SequenceId { get; set; }
    public string? Note { get; set; }
    public int? EstimatedDurationSeconds { get; set; }
}

/// <summary>Spatial presentation only: dragging a card never changes narrative order (spec §5).</summary>
public sealed class CanvasLayout : IVersioned, ITimestamped
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    /// <summary>Null means a shared layout; otherwise a personal layout.</summary>
    public Guid? OwnerId { get; set; }
    public string Name { get; set; } = "Main canvas";
    public Dictionary<string, CanvasNode> Nodes { get; set; } = [];
    public List<CanvasFrame> Frames { get; set; } = [];
    public CanvasViewport Viewport { get; set; } = new(0, 0, 1);
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed record CanvasNode(double X, double Y, bool Collapsed = false);
public sealed record CanvasFrame(string Id, string Title, double X, double Y, double Width, double Height, bool Collapsed = false, string? Color = null);
public sealed record CanvasViewport(double X, double Y, double Zoom);

public enum RevisionOrigin
{
    Import,
    Native,
}

/// <summary>An immutable published screenplay snapshot (spec §10).</summary>
public sealed class ScreenplayRevision : OntologyEntity
{
    public override ObjectType ObjectType => ObjectType.ScreenplayRevision;
    public Guid? ParentId { get; set; }
    public RevisionOrigin Origin { get; set; }
    public Guid? SourceArtifactId { get; set; }
    public Guid? ImportRunId { get; set; }
    public string Label { get; set; } = "";
    public string Checksum { get; set; } = "";
    public Dictionary<string, string> TitlePage { get; set; } = [];
    public int SceneCount { get; set; }
    public Guid? CreatedBy { get; set; }
}

/// <summary>A scene's content inside one screenplay revision.</summary>
public sealed class SceneRevision
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    public Guid SceneId { get; set; }
    public Guid ScreenplayRevisionId { get; set; }
    public int Ordinal { get; set; }
    public string Heading { get; set; } = "";
    public List<ScriptBlock> Blocks { get; set; } = [];
    public string Fingerprint { get; set; } = "";
    public List<string> Characters { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A typed screenplay block (spec §10 document model).</summary>
public sealed record ScriptBlock(string Type, string Text, bool Dual = false);
