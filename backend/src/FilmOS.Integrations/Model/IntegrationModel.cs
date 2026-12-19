using System.Text.Json;
using FilmOS.Ontology.Kernel;

namespace FilmOS.Integrations.Model;

/// <summary>A scoped connection to an external tool or file channel (spec §36).</summary>
public sealed class Connection : IVersioned, ITimestamped
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    public string ConnectorType { get; set; } = "";
    public string ConnectorVersion { get; set; } = "";
    public string Name { get; set; } = "";
    public JsonDocument Capabilities { get; set; } = JsonDocument.Parse("{}");
    /// <summary>Reference into a secrets vault; never the credential itself.</summary>
    public string? CredentialReference { get; set; }
    public bool Enabled { get; set; } = true;
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>An immutable raw source artifact (spec §35 data fidelity, ADR-0006).</summary>
public sealed class SourceArtifact
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    public string Sha256 { get; set; } = "";
    public string MediaType { get; set; } = "";
    public string? FileName { get; set; }
    public long SizeBytes { get; set; }
    public byte[] Content { get; set; } = [];
    public Guid? UploadedBy { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public string RetentionPolicy { get; set; } = "project-lifetime";
}

public enum RunStatus
{
    Pending,
    Running,
    /// <summary>Committed, though reconciliation cases may still be open.</summary>
    Succeeded,
    /// <summary>Identical artifact already imported: a no-op (INT-05).</summary>
    Duplicate,
    Failed,
}

public enum RunDirection { Import, Export }

/// <summary>A SyncRun specialised for file interchange (spec §36).</summary>
public sealed class ImportRun
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    public Guid ConnectionId { get; set; }
    public Guid? SourceArtifactId { get; set; }
    public RunDirection Direction { get; set; } = RunDirection.Import;
    public RunStatus Status { get; set; } = RunStatus.Pending;
    public string Trigger { get; set; } = "manual";
    public string ParserVersion { get; set; } = "";
    public string MappingVersion { get; set; } = "";
    public JsonDocument Counts { get; set; } = JsonDocument.Parse("{}");
    public JsonDocument Diagnostics { get; set; } = JsonDocument.Parse("[]");
    public Guid? DuplicateOfRunId { get; set; }
    public Guid? ScreenplayRevisionId { get; set; }
    public Guid? NarrativeVersionId { get; set; }
    public string? Error { get; set; }
    public string CorrelationId { get; set; } = "";
    public Guid? StartedBy { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
}

public enum BindingStatus { Active, Missing, Superseded }

/// <summary>Unique key: (ConnectionId, ExternalProjectKey, ObjectType, ExternalId) (spec §36).</summary>
public sealed class ExternalObjectBinding
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    public Guid ConnectionId { get; set; }
    public string ExternalProjectKey { get; set; } = "";
    public ObjectType ObjectType { get; set; }
    public string ExternalId { get; set; } = "";
    public Guid CanonicalId { get; set; }
    public string? SourceRevision { get; set; }
    public string? LastSeenHash { get; set; }
    public BindingStatus Status { get; set; } = BindingStatus.Active;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Field-level evidence for an imported assertion (spec §36 SourceAssertion, INT-04).</summary>
public sealed class ObjectProvenance
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    public Guid ObjectId { get; set; }
    public Guid ImportRunId { get; set; }
    public Guid? SourceArtifactId { get; set; }
    public string? ArtifactSha256 { get; set; }
    public string? SourceRevision { get; set; }
    public string ParserVersion { get; set; } = "";
    public string MappingVersion { get; set; } = "";
    public string MatchMethod { get; set; } = "";
    public List<string> FieldPaths { get; set; } = [];
    /// <summary>Evidence such as line numbers. Never confidential payloads.</summary>
    public JsonDocument Evidence { get; set; } = JsonDocument.Parse("{}");
    public DateTimeOffset RecordedAt { get; set; }
}

public enum ReconciliationStatus { Open, Resolved, Dismissed }

public enum ReconciliationResolution { LinkExisting, CreateNew, Reject }

/// <summary>An uncertain identity awaiting a human decision (INT-10).</summary>
public sealed class ReconciliationCase : IVersioned
{
    public Guid Id { get; set; } = Ids.New();
    public Guid ProjectId { get; set; }
    public Guid ImportRunId { get; set; }
    public Guid? ScreenplayRevisionId { get; set; }
    public ObjectType ObjectType { get; set; } = ObjectType.Scene;
    public int SourceOrdinal { get; set; }
    public string SourceLabel { get; set; } = "";
    public string Reason { get; set; } = "";
    /// <summary>Ranked candidates: [{ sceneId, score, evidence[] }].</summary>
    public JsonDocument Candidates { get; set; } = JsonDocument.Parse("[]");
    /// <summary>The normalized incoming record, held until resolution.</summary>
    public JsonDocument Incoming { get; set; } = JsonDocument.Parse("{}");
    /// <summary>A provisional scene created so the import is usable before resolution.</summary>
    public Guid? ProvisionalSceneId { get; set; }
    public ReconciliationStatus Status { get; set; } = ReconciliationStatus.Open;
    public ReconciliationResolution? Resolution { get; set; }
    public Guid? ResolvedSceneId { get; set; }
    public Guid? ResolvedBy { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
}
