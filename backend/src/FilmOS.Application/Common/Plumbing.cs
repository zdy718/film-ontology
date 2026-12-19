using System.Text.Json;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Model;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FilmOS.Application.Common;

/// <summary>Per-request identity and correlation. Filled by the API authentication layer (ADR-0005).</summary>
public sealed class RequestContext
{
    public Guid? UserId { get; set; }
    public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");

    public Guid RequireUser() =>
        UserId ?? throw new UnauthenticatedException();
}

public sealed class UnauthenticatedException() : DomainException("unauthenticated", "Authentication is required.");

/// <summary>Authorization abstraction (ADR-0005, spec §25). Replacing authentication leaves authorization untouched.</summary>
public interface IProjectAuthorizer
{
    Task<ProjectRole> RequireAsync(Guid projectId, ProjectRole minimum, CancellationToken ct = default);
    Task<ProjectRole> ReadAsync(Guid projectId, CancellationToken ct = default);
    Task<ProjectRole> WriteAsync(Guid projectId, CancellationToken ct = default);
    bool CanViewRestrictedFields(ProjectRole role);
    bool CanAccessFinance(ProjectRole role);
}

/// <summary>Server-side authorization on every object and action (spec §25). Non-members get 404.</summary>
public sealed class ProjectAccess(FilmOsDbContext db, RequestContext ctx) : IProjectAuthorizer
{
    private readonly Dictionary<Guid, ProjectRole?> _cache = [];

    public async Task<ProjectRole> RequireAsync(Guid projectId, ProjectRole minimum, CancellationToken ct = default)
    {
        var user = ctx.RequireUser();
        if (!_cache.TryGetValue(projectId, out var role))
        {
            role = await db.ProjectMembers.AsNoTracking()
                .Where(m => m.ProjectId == projectId && m.UserId == user)
                .Select(m => (ProjectRole?)m.Role)
                .FirstOrDefaultAsync(ct);
            _cache[projectId] = role;
        }
        if (role is null) throw new NotFoundException("Project", projectId);
        if (role < minimum) throw new ForbiddenException($"This action requires the {minimum} role.");
        return role.Value;
    }

    public Task<ProjectRole> ReadAsync(Guid projectId, CancellationToken ct = default) => RequireAsync(projectId, ProjectRole.Viewer, ct);
    public Task<ProjectRole> WriteAsync(Guid projectId, CancellationToken ct = default) => RequireAsync(projectId, ProjectRole.Editor, ct);
    public bool CanViewRestrictedFields(ProjectRole role) => role >= ProjectRole.Editor;
    public bool CanAccessFinance(ProjectRole role) => role >= ProjectRole.Editor;
}

/// <summary>Writes ontology objects, audit and outbox rows into the same unit of work (ADR-0004).</summary>
public sealed class OntologyWriter(FilmOsDbContext db, RequestContext ctx, IClock clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public FilmOsDbContext Db => db;
    public DateTimeOffset Now => clock.UtcNow;

    public T Register<T>(T entity) where T : OntologyEntity
    {
        db.OntologyObjects.Add(new OntologyObject
        {
            ProjectId = entity.ProjectId,
            Id = entity.Id,
            ObjectType = entity.ObjectType,
            CreatedAt = clock.UtcNow,
        });
        db.Add(entity);
        return entity;
    }

    public async Task SetRetiredAsync(Guid projectId, Guid objectId, bool retired, CancellationToken ct)
    {
        var reg = await db.OntologyObjects.FirstAsync(o => o.ProjectId == projectId && o.Id == objectId, ct);
        reg.Retired = retired;
    }

    public void Audit(Guid projectId, string action, Guid? objectId = null, ObjectType? type = null, object? changes = null) =>
        db.AuditLog.Add(new AuditEntry
        {
            ProjectId = projectId,
            ActorId = ctx.UserId,
            Action = action,
            ObjectId = objectId,
            ObjectType = type?.ToString(),
            Changes = changes is null ? null : JsonSerializer.SerializeToDocument(changes, Json),
            CorrelationId = ctx.CorrelationId,
            At = clock.UtcNow,
        });

    /// <summary>Events carry IDs and minimal metadata, never script text (spec §24).</summary>
    public void Emit(string eventType, Guid projectId, Guid? objectId = null, long? objectVersion = null, object? payload = null) =>
        db.Outbox.Add(new OutboxMessage
        {
            EventType = eventType,
            ProjectId = projectId,
            ObjectId = objectId,
            ObjectVersion = objectVersion,
            Payload = JsonSerializer.SerializeToDocument(payload ?? new { }, Json),
            CorrelationId = ctx.CorrelationId,
            OccurredAt = clock.UtcNow,
        });

    public Task SaveAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

/// <summary>Replays a stored response for a repeated idempotency key (spec §24 command example).</summary>
public sealed class Idempotency(FilmOsDbContext db, RequestContext ctx, IClock clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<T> RunAsync<T>(Guid projectId, string? key, string operation, Func<Task<T>> action, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key)) return await action();
        if (key.Length > 128) throw new DomainValidationException("invalid_idempotency_key", "Idempotency key must be at most 128 characters.");
        var actor = ctx.RequireUser();

        var existing = await db.IdempotencyRecords.AsNoTracking()
            .FirstOrDefaultAsync(r => r.ProjectId == projectId && r.ActorId == actor && r.Key == key, ct);
        if (existing is not null) return Replay<T>(existing, operation);

        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var result = await action();
        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            ProjectId = projectId,
            ActorId = actor,
            Key = key,
            Operation = operation,
            Response = JsonSerializer.SerializeToDocument(result, Json),
            CreatedAt = clock.UtcNow,
        });
        try
        {
            await db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent request with the same key won. Roll back ours and replay theirs.
            if (tx is not null) await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            var winner = await db.IdempotencyRecords.AsNoTracking()
                .FirstAsync(r => r.ProjectId == projectId && r.ActorId == actor && r.Key == key, ct);
            return Replay<T>(winner, operation);
        }
    }

    private static T Replay<T>(IdempotencyRecord record, string operation)
    {
        if (record.Operation != operation)
            throw new ConflictException("idempotency_key_reused", "This idempotency key was already used for a different operation.");
        return record.Response.Deserialize<T>(Json)!;
    }
}

public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);
