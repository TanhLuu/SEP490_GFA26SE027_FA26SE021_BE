using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Projections;
using BizConnect.B2BNetworking.Infrastructure.External;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class OutboxStore(B2BNetworkingDbContext db) : IOutboxStore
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
}
