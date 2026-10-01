using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.IAM.Infrastructure.Integration;

/// <summary>Fail-closed placeholder: no transport selection or successful delivery is implied by registration.</summary>
public sealed class UnconfiguredIntegrationPublisher : IIntegrationEventPublisher
{
    public bool IsConfigured => false;
    public Task PublishAsync(IntegrationEnvelope envelope, CancellationToken ct) =>
        throw new InvalidOperationException("INTEGRATION_TRANSPORT_UNCONFIGURED");
}

/// <summary>Publishes bounded batches with PostgreSQL row locks held through transport acceptance and commit.</summary>
/// <remarks>SKIP LOCKED coordinates instances without a lease table. Acceptance followed by a failed commit
/// permits redelivery with the same EventId: consumers must deduplicate. This is not exactly-once delivery.</remarks>
public sealed class OutboxDispatcher(IAMDbContext db, IIntegrationEventPublisher publisher, MessagingOptions options, TimeProvider clock)
{
    public async Task<int> DispatchAsync(CancellationToken ct = default)
    {
        if (!options.Enabled || !publisher.IsConfigured) return 0;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        // A durable retry deadline in reserved JSON survives restarts. OccurredAt is never repurposed.
        var rows = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM outbox_message
            WHERE status = 'PENDING' OR (status = 'FAILED' AND retry_count < {options.MaxRetryCount}
                AND COALESCE((payload -> '_dispatch' ->> 'notBefore')::bigint, 0) <= {now})
            ORDER BY occurred_at, event_id LIMIT {options.BatchSize} FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);
        try
        {
            foreach (var row in rows)
            {
                ct.ThrowIfCancellationRequested();
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(options.PublishTimeout);
                try
                {
                    if (System.Text.Encoding.UTF8.GetByteCount(row.Payload.RootElement.GetRawText()) > options.MaxPayloadBytes)
                        throw new InvalidOperationException("EVENT_TOO_LARGE");
                    await publisher.PublishAsync(EventMetadata.Envelope(row), timeout.Token);
                    ct.ThrowIfCancellationRequested();
                    row.Status = OutboxMessageStatus.PUBLISHED;
                    row.PublishedAt = clock.GetUtcNow(); row.LastError = null;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception)
                {
                    // Provider exception messages may contain credentials or message bodies.
                    row.Status = OutboxMessageStatus.FAILED; row.RetryCount++;
                    row.LastError = "PUBLISH_FAILED";
                    EventMetadata.RetryAt(row, clock.GetUtcNow() + options.RetryDelay(row.RetryCount));
                }
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return rows.Count;
        }
        finally { db.ChangeTracker.Clear(); }
    }
}

/// <summary>Creates an isolated unit of work per poll; shutdown cancellation rolls back uncommitted claims.</summary>
public sealed class OutboxWorker(IServiceScopeFactory scopes, MessagingOptions options, ILogger<OutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("IAM outbox poll failed; retrying after configured polling interval."); }
            try { await Task.Delay(options.PollingInterval, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
