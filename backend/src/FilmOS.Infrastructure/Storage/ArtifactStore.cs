using FilmOS.Infrastructure.Persistence;
using FilmOS.Integrations.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Infrastructure.Storage;

/// <summary>Raw source artifact persistence behind an interface (ADR-0006): PostgreSQL for MVP, replaceable by S3/MinIO.</summary>
public interface IArtifactStore
{
    Task<SourceArtifact?> FindByShaAsync(Guid projectId, string sha256, CancellationToken ct = default);
    Task<SourceArtifact> StageAsync(Guid projectId, string sha256, string mediaType, string? fileName, byte[] content, Guid? uploadedBy, CancellationToken ct = default);
    Task<byte[]?> ReadContentAsync(Guid projectId, Guid artifactId, CancellationToken ct = default);
}

public sealed class ArtifactStorageOptions
{
    /// <summary>"Postgres" (default, ADR-0006) or "FileSystem" (local directory stand-in for S3/MinIO object storage).</summary>
    public string Provider { get; set; } = "Postgres";
    public string? RootPath { get; set; }
}

public sealed class PostgresArtifactStore(FilmOsDbContext db, IClock clock) : IArtifactStore
{
    public Task<SourceArtifact?> FindByShaAsync(Guid projectId, string sha256, CancellationToken ct = default) =>
        db.SourceArtifacts.AsNoTracking().FirstOrDefaultAsync(a => a.ProjectId == projectId && a.Sha256 == sha256, ct);

    public Task<SourceArtifact> StageAsync(Guid projectId, string sha256, string mediaType, string? fileName, byte[] content, Guid? uploadedBy, CancellationToken ct = default)
    {
        var artifact = new SourceArtifact
        {
            ProjectId = projectId,
            Sha256 = sha256,
            MediaType = mediaType,
            FileName = fileName,
            SizeBytes = content.Length,
            Content = content,
            UploadedBy = uploadedBy,
            ReceivedAt = clock.UtcNow,
        };
        db.SourceArtifacts.Add(artifact);
        return Task.FromResult(artifact);
    }

    public async Task<byte[]?> ReadContentAsync(Guid projectId, Guid artifactId, CancellationToken ct = default) =>
        await db.SourceArtifacts.AsNoTracking()
            .Where(a => a.ProjectId == projectId && a.Id == artifactId)
            .Select(a => a.Content)
            .FirstOrDefaultAsync(ct);
}

/// <summary>Object-storage-style disk backend storing blobs by (projectId, sha256) outside the DB row.</summary>
public sealed class FileSystemArtifactStore(FilmOsDbContext db, IClock clock, ArtifactStorageOptions options) : IArtifactStore
{
    private string Root => string.IsNullOrWhiteSpace(options.RootPath)
        ? Path.Combine(Path.GetTempPath(), "filmos-artifacts")
        : options.RootPath;

    public Task<SourceArtifact?> FindByShaAsync(Guid projectId, string sha256, CancellationToken ct = default) =>
        db.SourceArtifacts.AsNoTracking().FirstOrDefaultAsync(a => a.ProjectId == projectId && a.Sha256 == sha256, ct);

    public async Task<SourceArtifact> StageAsync(Guid projectId, string sha256, string mediaType, string? fileName, byte[] content, Guid? uploadedBy, CancellationToken ct = default)
    {
        var dir = Path.Combine(Root, projectId.ToString("N"));
        Directory.CreateDirectory(dir);
        var blobPath = Path.Combine(dir, sha256);
        if (!File.Exists(blobPath)) await File.WriteAllBytesAsync(blobPath, content, ct);
        var artifact = new SourceArtifact
        {
            ProjectId = projectId,
            Sha256 = sha256,
            MediaType = mediaType,
            FileName = fileName,
            SizeBytes = content.Length,
            Content = [], // Stored out-of-band; metadata row remains canonical.
            UploadedBy = uploadedBy,
            ReceivedAt = clock.UtcNow,
        };
        db.SourceArtifacts.Add(artifact);
        return artifact;
    }

    public async Task<byte[]?> ReadContentAsync(Guid projectId, Guid artifactId, CancellationToken ct = default)
    {
        var meta = await db.SourceArtifacts.AsNoTracking()
            .Where(a => a.ProjectId == projectId && a.Id == artifactId)
            .Select(a => new { a.Sha256, a.Content })
            .FirstOrDefaultAsync(ct);
        if (meta is null) return null;
        if (meta.Content.Length > 0) return meta.Content;
        var blobPath = Path.Combine(Root, projectId.ToString("N"), meta.Sha256);
        return File.Exists(blobPath) ? await File.ReadAllBytesAsync(blobPath, ct) : null;
    }
}
