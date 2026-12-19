using System.Text.Json;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;

namespace FilmOS.Ontology.Model;

public sealed class UserAccount
{
    public Guid Id { get; set; } = Ids.New();
    public string DisplayName { get; set; } = "";
    public string? Email { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public enum ProjectMode
{
    /// <summary>Personal/private project in a single product (adoption pattern 1).</summary>
    Standalone,
    /// <summary>Linked into a connected production; publication is explicit (pattern 2).</summary>
    Connected,
}

/// <summary>Tenant/scope root. Not itself an ontology object.</summary>
public sealed class Project : IVersioned, ITimestamped
{
    public Guid Id { get; set; } = Ids.New();
    public string Title { get; set; } = "";
    public string Format { get; set; } = "feature";
    public string TimeZone { get; set; } = "UTC";
    public int FrameRateNumerator { get; set; } = 24;
    public int FrameRateDenominator { get; set; } = 1;
    public string? Logline { get; set; }
    public ProjectMode Mode { get; set; } = ProjectMode.Standalone;
    /// <summary>Project-level AI-off switch (spec §19).</summary>
    public bool AiEnabled { get; set; }
    public Guid OwnerId { get; set; }
    public bool Archived { get; set; }
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ProjectMember
{
    public Guid ProjectId { get; set; }
    public Guid UserId { get; set; }
    public ProjectRole Role { get; set; }
    public DateTimeOffset AddedAt { get; set; }
}

/// <summary>Registry row for every ontology object. Composite FK target for typed tables and relations (ADR-0002).</summary>
public sealed class OntologyObject
{
    public Guid ProjectId { get; set; }
    public Guid Id { get; set; }
    public ObjectType ObjectType { get; set; }
    public bool Retired { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A typed link: a domain fact with provenance, state and scope (spec §16).</summary>
public sealed class Relation : IVersioned, ITimestamped
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    public string Type { get; set; } = "";
    public Guid SourceId { get; set; }
    public ObjectType SourceType { get; set; }
    public Guid TargetId { get; set; }
    public ObjectType TargetType { get; set; }
    public RelationStrength Strength { get; set; } = RelationStrength.Strict;
    public RelationStatus Status { get; set; } = RelationStatus.Asserted;
    public Origin Origin { get; set; } = Origin.User;
    public double? Confidence { get; set; }
    public string? Note { get; set; }
    /// <summary>Optional narrative version scope (e.g. a REVEALS that only holds in one cut).</summary>
    public Guid? NarrativeVersionId { get; set; }
    public Guid? CreatedBy { get; set; }
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AuditEntry
{
    public long Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = "";
    public Guid? ObjectId { get; set; }
    public string? ObjectType { get; set; }
    public JsonDocument? Changes { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset At { get; set; }
}

public sealed class OutboxMessage
{
    public Guid Id { get; set; } = Ids.New();
    public string EventType { get; set; } = "";
    public string SchemaVersion { get; set; } = "1.0";
    public Guid ProjectId { get; set; }
    public Guid? ObjectId { get; set; }
    public long? ObjectVersion { get; set; }
    /// <summary>References and minimal metadata only; never script text (spec §24).</summary>
    public JsonDocument Payload { get; set; } = JsonDocument.Parse("{}");
    public string? CorrelationId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}

public sealed class IdempotencyRecord
{
    public Guid ProjectId { get; set; }
    public Guid ActorId { get; set; }
    public string Key { get; set; } = "";
    public string Operation { get; set; } = "";
    public JsonDocument Response { get; set; } = JsonDocument.Parse("{}");
    public DateTimeOffset CreatedAt { get; set; }
}
