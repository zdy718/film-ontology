namespace FilmOS.Ontology.Kernel;

/// <summary>Opaque, immutable, time-ordered identifiers (ADR-0002).</summary>
public static class Ids
{
    public static Guid New() => Guid.CreateVersion7();
}

/// <summary>Every kind of object that can participate in typed relations.</summary>
public enum ObjectType
{
    Idea,
    StoryEvent,
    Scene,
    Character,
    Sequence,
    StoryLocation,
    NarrativeVersion,
    NarrativeItem,
    Beat,
    KnowledgeFact,
    ScreenplayRevision,
    Requirement,
    Shot,
    Clip,
    Resource,
    Take,
    MediaAsset,
}

/// <summary>"Uncertainty is data" (spec §2): distinct states, never collapsed into null.</summary>
public enum Certainty
{
    Known,
    Approximate,
    Unknown,
    Disputed,
    DeliberatelyAmbiguous,
}

public enum ProjectRole
{
    Viewer = 0,
    Editor = 1,
    Owner = 2,
}

public enum Visibility
{
    /// <summary>Only the author sees it; excluded from exports and connected projections (INT-06).</summary>
    Private,
    Project,
}

/// <summary>Who or what produced an assertion.</summary>
public enum Origin
{
    User,
    Import,
    Ai,
    System,
}

public interface IVersioned
{
    long Version { get; set; }
}

public interface ITimestamped
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Base for project-scoped ontology objects registered in <c>ontology_objects</c>.</summary>
public abstract class OntologyEntity : IVersioned, ITimestamped
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public abstract ObjectType ObjectType { get; }
}
