using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class OutboxMessageRepository(PlatformTenantDbContext dbContext) : IOutboxMessageRepository
{
    public async Task<IReadOnlyList<OutboxMessage>> ClaimDueAsync(DateTimeOffset now, int batchSize,
        int maxRetryCount, TimeSpan leaseDuration, CancellationToken cancellationToken)
        => await ClaimCoreAsync(now, batchSize, maxRetryCount, leaseDuration, false, cancellationToken);

    public Task<IReadOnlyList<OutboxMessage>> ClaimInvoiceDueAsync(DateTimeOffset now, int batchSize, int maxRetryCount,
        TimeSpan leaseDuration, CancellationToken ct) => ClaimCoreAsync(now, batchSize, maxRetryCount, leaseDuration, true, ct);

    private async Task<IReadOnlyList<OutboxMessage>> ClaimCoreAsync(DateTimeOffset now, int batchSize, int maxRetryCount,
        TimeSpan leaseDuration, bool invoice, CancellationToken cancellationToken)
    {
        if (batchSize is < 1 or > 200 || maxRetryCount < 1 || leaseDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(batchSize), "Claim bounds and lease duration must be positive; batch size must not exceed 200.");
        var at = now.ToUniversalTime();
        var prepare = invoice ? SubscriptionInvoiceRequest.EventType : IntegrationEventTypes.AssociationAdminAccessPreparationRequested;
        var activate = invoice ? SubscriptionInvoiceRequest.EventType : IntegrationEventTypes.AssociationAdminAccessActivationRequested;
        var revoke = invoice ? SubscriptionInvoiceRequest.EventType : IntegrationEventTypes.AssociationAdminAccessRevocationRequested;
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        OutboxMessage[] messages;
        if (dbContext.Database.IsNpgsql())
        {
            // Eligibility, locking and bounded selection are one parameterized PostgreSQL statement.
            messages = await dbContext.OutboxMessages.FromSqlInterpolated($"""
                SELECT * FROM outbox_messages
                WHERE event_type IN ({prepare}, {activate}, {revoke})
                  AND (status = 'PENDING' OR (status = 'FAILED' AND next_attempt_at IS NOT NULL))
                  AND retry_count < {maxRetryCount}
                  AND (next_attempt_at IS NULL OR next_attempt_at <= {at})
                  AND (claim_token IS NULL OR lease_until <= {at})
                ORDER BY occurred_at, event_id
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
                """).AsNoTracking().ToArrayAsync(cancellationToken);
        }
        else
        {
            // SQLite characterization only; production multi-instance guarantees use Npgsql above.
            var candidates = await dbContext.OutboxMessages.AsNoTracking()
                .Where(m => m.EventType == prepare || m.EventType == activate || m.EventType == revoke).ToArrayAsync(cancellationToken);
            messages = candidates.Where(m => m.RetryCount < maxRetryCount
                    && (m.Status == OutboxMessageStatus.PENDING || (m.Status == OutboxMessageStatus.FAILED && m.NextAttemptAt.HasValue))
                    && (!m.NextAttemptAt.HasValue || m.NextAttemptAt <= at)
                    && (!m.ClaimToken.HasValue || m.LeaseUntil <= at))
                .OrderBy(m => m.OccurredAt).ThenBy(m => m.EventId).Take(batchSize).ToArray();
        }
        foreach (var message in messages)
        {
            dbContext.Attach(message);
            message.Claim(Guid.NewGuid(), at, leaseDuration);
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        foreach (var message in messages) dbContext.Entry(message).State = EntityState.Detached;
        return messages;
    }

    // Atomic compare-and-set. Expiry permits reclaim; token replacement revokes ownership.
    public async Task<bool> MarkPublishedAsync(Guid eventId, Guid claimToken, DateTimeOffset publishedAt, CancellationToken cancellationToken) =>
        await Owned(eventId, claimToken).ExecuteUpdateAsync(setters => setters
            .SetProperty(m => m.Status, OutboxMessageStatus.PUBLISHED)
            .SetProperty(m => m.PublishedAt, publishedAt.ToUniversalTime())
            .SetProperty(m => m.LastError, (string?)null)
            .SetProperty(m => m.NextAttemptAt, (DateTimeOffset?)null)
            .SetProperty(m => m.ClaimToken, (Guid?)null)
            .SetProperty(m => m.LeaseUntil, (DateTimeOffset?)null), cancellationToken) == 1;

    public async Task<bool> MarkFailedAsync(Guid eventId, Guid claimToken, string error, DateTimeOffset failedAt,
        TimeSpan retryDelay, CancellationToken cancellationToken)
    {
        if (retryDelay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(retryDelay));
        var diagnostic = BoundedError(error);
        var next = failedAt.ToUniversalTime().Add(retryDelay);
        return await Owned(eventId, claimToken).ExecuteUpdateAsync(setters => setters
            .SetProperty(m => m.Status, OutboxMessageStatus.FAILED)
            .SetProperty(m => m.RetryCount, m => m.RetryCount + 1)
            .SetProperty(m => m.LastError, diagnostic)
            .SetProperty(m => m.NextAttemptAt, next)
            .SetProperty(m => m.ClaimToken, (Guid?)null)
            .SetProperty(m => m.LeaseUntil, (DateTimeOffset?)null), cancellationToken) == 1;
    }

    public async Task<bool> MarkTerminalFailureAsync(Guid eventId, Guid claimToken, string error, CancellationToken cancellationToken)
    {
        var diagnostic = BoundedError(error);
        return await Owned(eventId, claimToken).ExecuteUpdateAsync(setters => setters
            .SetProperty(m => m.Status, OutboxMessageStatus.FAILED)
            .SetProperty(m => m.RetryCount, m => m.RetryCount + 1)
            .SetProperty(m => m.LastError, diagnostic)
            .SetProperty(m => m.NextAttemptAt, (DateTimeOffset?)null)
            .SetProperty(m => m.ClaimToken, (Guid?)null)
            .SetProperty(m => m.LeaseUntil, (DateTimeOffset?)null), cancellationToken) == 1;
    }

    private IQueryable<OutboxMessage> Owned(Guid eventId, Guid token)
    {
        if (token == Guid.Empty) throw new ArgumentException("Claim token must not be empty.", nameof(token));
        return dbContext.OutboxMessages.Where(m => m.EventId == eventId && m.ClaimToken == token);
    }

    private static string BoundedError(string error) => string.IsNullOrWhiteSpace(error)
        ? throw new ArgumentException("Diagnostic must not be empty.", nameof(error))
        : error.Length <= 2000 ? error : error[..2000];
}
