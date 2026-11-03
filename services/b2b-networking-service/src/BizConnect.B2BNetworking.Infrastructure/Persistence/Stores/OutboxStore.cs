using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Projections;
using BizConnect.B2BNetworking.Infrastructure.Messaging;
using BizConnect.B2BNetworking.Infrastructure.External;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class OutboxStore(B2BNetworkingDbContext db, IClock clock) : IOutboxStore
{
    // The caller commits with the business mutation. No producer is registered.
    public Task AddAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        ProjectionValidation.Require(message.EventId != Guid.Empty && message.Status == OutboxStatus.PENDING &&
            message.PublishedAt is null && message.RetryCount == 0);
        ProjectionValidation.Envelope(new IntegrationEnvelope(message.EventId, message.EventType, "B2BNetworking",
            message.AggregateType, message.AggregateId, message.PayloadVersion, message.Payload, message.OccurredAt));
        db.Outbox.Add(message);
        return Task.CompletedTask;
    }
    public async Task<IReadOnlyList<OutboxMessage>> GetPendingAsync(int limit, CancellationToken cancellationToken)
    {
        if (limit is < 1 or > 100) throw new RequestFailure(400, "INVALID_OUTBOX_BATCH");
        return await db.Outbox.AsNoTracking().Where(x => (x.Status == OutboxStatus.PENDING || x.Status == OutboxStatus.FAILED)
            && x.EventType != MemberBenefitReleaseQueue.EventType)
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.EventId).Take(limit).ToListAsync(cancellationToken);
    }
    public async Task MarkPublishedAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var message = await db.Outbox.FindAsync([eventId], cancellationToken)
            ?? throw new RequestFailure(404, "OUTBOX_MESSAGE_NOT_FOUND");
        if (message.Status == OutboxStatus.PUBLISHED) return;
        message.Status = OutboxStatus.PUBLISHED;
        message.PublishedAt = clock.UtcNow;
        message.LastError = null;
        await db.SaveChangesAsync(cancellationToken);
    }
    public async Task MarkFailedAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var message = await db.Outbox.FindAsync([eventId], cancellationToken)
            ?? throw new RequestFailure(404, "OUTBOX_MESSAGE_NOT_FOUND");
        if (message.Status == OutboxStatus.PUBLISHED) return;
        message.Status = OutboxStatus.FAILED;
        message.RetryCount++;
        message.LastError = "OUTBOX_PUBLISH_FAILED";
        await db.SaveChangesAsync(cancellationToken);
    }
}
