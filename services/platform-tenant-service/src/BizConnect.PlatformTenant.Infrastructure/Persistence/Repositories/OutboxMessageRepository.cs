using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class OutboxMessageRepository(PlatformTenantDbContext dbContext)
    : IOutboxMessageRepository
{
    public async Task<IReadOnlyList<OutboxMessage>> GetDueAsync(
        DateTimeOffset now,
        int batchSize,
        int maxRetryCount,
        CancellationToken cancellationToken)
    {
        var normalizedNow = now.ToUniversalTime();
        // This repository feeds the IAM dispatcher only. Billing/unknown types remain pending
        // until a dedicated transport is configured; never consume retry budget or mark success.
        var query = dbContext.OutboxMessages.AsNoTracking().Where(message =>
            message.EventType == BizConnect.PlatformTenant.Application.Integration.IntegrationEventTypes.AssociationAdminAccessPreparationRequested
            || message.EventType == BizConnect.PlatformTenant.Application.Integration.IntegrationEventTypes.AssociationAdminAccessActivationRequested);
        if (dbContext.Database.IsNpgsql())
        {
            return await query
                .Where(message =>
                    (message.Status == OutboxMessageStatus.PENDING
                        || message.Status == OutboxMessageStatus.FAILED)
                    && message.RetryCount < maxRetryCount
                    && (!message.NextAttemptAt.HasValue
                        || message.NextAttemptAt.Value <= normalizedNow))
                .OrderBy(message => message.OccurredAt)
                .Take(batchSize)
                .ToArrayAsync(cancellationToken);
        }

        var messages = await query.ToArrayAsync(cancellationToken);
        return messages
            .Where(message =>
                (message.Status == OutboxMessageStatus.PENDING
                    || message.Status == OutboxMessageStatus.FAILED)
                && message.RetryCount < maxRetryCount
                && (!message.NextAttemptAt.HasValue
                    || message.NextAttemptAt.Value <= normalizedNow))
            .OrderBy(message => message.OccurredAt)
            .Take(batchSize)
            .ToArray();
    }

    public async Task MarkPublishedAsync(
        Guid eventId,
        DateTimeOffset publishedAt,
        CancellationToken cancellationToken)
    {
        var message = await dbContext.OutboxMessages.SingleOrDefaultAsync(
            item => item.EventId == eventId,
            cancellationToken)
            ?? throw new NotFoundException($"OutboxMessage '{eventId}' was not found.");
        if (message.Status == OutboxMessageStatus.PUBLISHED)
        {
            return;
        }

        message.MarkPublished(publishedAt);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkFailedAsync(
        Guid eventId,
        string error,
        DateTimeOffset failedAt,
        TimeSpan retryDelay,
        CancellationToken cancellationToken)
    {
        var message = await dbContext.OutboxMessages.SingleOrDefaultAsync(
            item => item.EventId == eventId,
            cancellationToken)
            ?? throw new NotFoundException($"OutboxMessage '{eventId}' was not found.");
        if (message.Status == OutboxMessageStatus.PUBLISHED)
        {
            return;
        }

        var boundedError = error.Length <= 2000 ? error : error[..2000];
        message.MarkFailed(boundedError, failedAt, retryDelay);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
