using System.Text.Json;
using System.Text.Json.Serialization;

namespace FilmOS.Integrations.Identity;

/// <summary>Companion manifest written alongside exports to improve reimport matching (spec §36).
/// The external tool does not need to preserve it; without it we fall back to conservative reconciliation.</summary>
public sealed record IdentityManifest(
    [property: JsonPropertyName("schema")] string Schema,
    [property: JsonPropertyName("projectId")] Guid ProjectId,
    [property: JsonPropertyName("narrativeVersionId")] Guid? NarrativeVersionId,
    [property: JsonPropertyName("generatedAt")] DateTimeOffset GeneratedAt,
    [property: JsonPropertyName("artifactSha256")] string? ArtifactSha256,
    [property: JsonPropertyName("scenes")] IReadOnlyList<ManifestScene> Scenes)
{
    public const string SchemaId = "filmos.identity-manifest/1";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static IdentityManifest? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var m = JsonSerializer.Deserialize<IdentityManifest>(json, Json);
            return m?.Schema == SchemaId ? m : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed record ManifestScene(
    [property: JsonPropertyName("canonicalId")] Guid CanonicalId,
    [property: JsonPropertyName("ordinal")] int Ordinal,
    [property: JsonPropertyName("heading")] string Heading,
    [property: JsonPropertyName("fingerprint")] string Fingerprint);
