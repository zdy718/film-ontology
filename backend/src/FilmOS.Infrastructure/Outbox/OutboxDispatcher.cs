using FilmOS.Infrastructure.Persistence;
using FilmOS.Ontology.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FilmOS.Infrastructure.Outbox;

/// <summary>A consumer of domain events. It must be idempotent: delivery is at-least-once (ADR-0004).</summary>
public interface IDomainEventHandler
{
    bool Handles(string eventType);
    Task HandleAsync(OutboxMessage message, CancellationToken ct);
}

/// <summary>Placeholder consumer that records dispatch. Projection and search workers plug in here later.</summary>
public sealed class LoggingEventHandler(ILogger<LoggingEventHandler> logger) : IDomainEventHandler
{
    public bool Handles(string eventType) => true;

    public Task HandleAsync(OutboxMessage message, CancellationToken ct)
    {
        logger.LogDebug("Event {EventType} {EventId} project={ProjectId} object={ObjectId} v{Version} corr={CorrelationId}",
            message.EventType, message.Id, message.ProjectId, message.ObjectId, message.ObjectVersion, message.CorrelationId);
        return Task.CompletedTask;
    }
}

public sealed class OutboxOptions
{
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);
    public int BatchSize { get; set; } = 100;
    public int MaxAttempts { get; set; } = 10;
    public bool Enabled { get; set; } = true;
}

/// <summary>Polls pending outbox rows with SKIP LOCKED so that several workers can run safely.</summary>
public sealed class OutboxDispatcher(IServiceScopeFactory scopes, OutboxOptions options, ILogger<OutboxDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var processed = await DispatchBatchAsync(stoppingToken);
                if (processed == 0) await Task.Delay(options.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Outbox dispatch failed; retrying after delay.");
                await Task.Delay(options.PollInterval, stoppingToken);
            }
        }
    }

    public async Task<int> DispatchBatchAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmOsDbContext>();
        var handlers = scope.ServiceProvider.GetServices<IDomainEventHandler>().ToList();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var batch = await db.Outbox
            .FromSqlInterpolated($"""
                SELECT * FROM outbox_messages
                WHERE processed_at IS NULL AND attempts < {options.MaxAttempts}
                ORDER BY occurred_at
                LIMIT {options.BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(ct);

        foreach (var msg in batch)
        {
            try
            {
                foreach (var h in handlers.Where(h => h.Handles(msg.EventType)))
                    await h.HandleAsync(msg, ct);
                msg.ProcessedAt = clock.UtcNow;
                msg.LastError = null;
            }
            catch (Exception ex)
            {
                msg.Attempts++;
                msg.LastError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                logger.LogWarning(ex, "Handler failed for event {EventId} ({EventType}), attempt {Attempt}.", msg.Id, msg.EventType, msg.Attempts);
            }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return batch.Count;
    }

    /// <summary>Resets attempts on dead-lettered messages so they can be re-dispatched (spec §39).</summary>
    public async Task<int> ReplayDeadLettersAsync(Guid projectId, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmOsDbContext>();
        var dead = await db.Outbox
            .Where(m => m.ProjectId == projectId && m.ProcessedAt == null && m.Attempts >= options.MaxAttempts)
            .ToListAsync(ct);
        foreach (var m in dead)
        {
            m.Attempts = 0;
            m.LastError = null;
        }
        if (dead.Count > 0) await db.SaveChangesAsync(ct);
        return dead.Count;
    }
}
