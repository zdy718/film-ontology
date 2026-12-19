namespace FilmOS.Integrations.Connectors;

/// <summary>Spec §37 public connector contract (C# side). Features absent from the manifest are unsupported, never simulated.</summary>
public sealed record ConnectorManifest(
    string Id,
    string Version,
    string ContractVersion,
    IReadOnlyList<string> SupportedTypes,
    ConnectorCapabilities Capabilities,
    IReadOnlyList<string> SupportedSourceVersions,
    IReadOnlyList<FieldFidelity> FieldMappings);

public sealed record ConnectorCapabilities(bool ImportFile, bool ExportFile, bool IncrementalRead, bool Write, bool Webhook);

public enum Fidelity { Exact, Transformed, Approximate, Unsupported, Excluded }

public sealed record FieldFidelity(string Field, Fidelity Fidelity, string? Note = null);

public sealed record SourceRecord(string ExternalProjectKey, string ExternalId, string ObjectType, string? SourceRevision, object Payload, string? ArtifactHash);

/// <summary>A file-only adapter implements this instead of pretending to offer incremental reads.</summary>
public interface IFileConnector
{
    ConnectorManifest Manifest { get; }
}

public static class FountainConnector
{
    public const string Type = "fountain-file";

    public static readonly ConnectorManifest Manifest = new(
        Id: Type,
        Version: "0.1.0",
        ContractVersion: "1.0",
        SupportedTypes: ["Scene", "ScreenplayRevision", "Character"],
        Capabilities: new(ImportFile: true, ExportFile: true, IncrementalRead: false, Write: false, Webhook: false),
        SupportedSourceVersions: ["fountain-1.1"],
        FieldMappings:
        [
            new("scene.heading", Fidelity.Exact),
            new("scene.number", Fidelity.Exact, "Display label only; never identity."),
            new("scene.blocks.action|dialogue|character|parenthetical|transition", Fidelity.Exact),
            new("scene.blocks.dual_dialogue", Fidelity.Exact),
            new("scene.blocks.centered|lyric|section|synopsis|note|page_break", Fidelity.Exact),
            new("scene.blocks.boneyard", Fidelity.Transformed, "Preserved as a block; excluded from the content fingerprint."),
            new("inline.emphasis", Fidelity.Approximate, "Markup is preserved verbatim, not interpreted."),
            new("whitespace/indentation", Fidelity.Transformed, "Normalised; byte-identical round trips are not promised."),
            new("title_page", Fidelity.Exact),
            new("identity", Fidelity.Transformed, "Inline [[filmos:scene=…]] markers plus a companion manifest."),
            new("idea.private", Fidelity.Excluded, "Private ideas are never exported (INT-06)."),
            new("story_event|precedes|canvas", Fidelity.Unsupported, "Use the narrative JSON export instead."),
        ]);
}
