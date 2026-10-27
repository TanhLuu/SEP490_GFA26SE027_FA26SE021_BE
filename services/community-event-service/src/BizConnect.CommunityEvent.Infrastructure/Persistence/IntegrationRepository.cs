using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Domain.Integration;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;

public sealed class IntegrationRepository(CommunityEventDbContext db) : IInboxRepository, IOutboxRepository
{
    public Task<InboxMessage?> FindAsync(Guid eventId, CancellationToken cancellationToken = default) =>
        db.InboxMessages.SingleOrDefaultAsync(x => x.EventId == eventId, cancellationToken);

    public async Task<bool> ReceiveAsync(InboxMessage message, CancellationToken cancellationToken = default)
    {
        if (message.Status != InboxStatus.PENDING) throw new ArgumentException("Only new messages can be received.");
        // Atomic conflict handling does not flush unrelated changes or abort the caller's transaction.
        if (db.Database.IsNpgsql())
            return await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO inbox_messages
                (event_id, event_type, producer_service, aggregate_type, aggregate_id, payload_version,
                 payload, occurred_at, received_at, status, retry_count)
                VALUES ({message.EventId}, {message.EventType}, {message.ProducerService},
                        {message.AggregateType}, {message.AggregateId}, {message.PayloadVersion},
                        CAST({message.Payload} AS jsonb), {message.OccurredAt}, {message.ReceivedAt}, 'PENDING', 0)
                ON CONFLICT (event_id) DO NOTHING
                """, cancellationToken) == 1;
        // SQLite is supported only for the fast relational test suite.
        if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            return await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO inbox_messages
                (event_id, event_type, producer_service, aggregate_type, aggregate_id, payload_version,
                 payload, occurred_at, received_at, status, retry_count)
                VALUES ({message.EventId}, {message.EventType}, {message.ProducerService},
                        {message.AggregateType}, {message.AggregateId}, {message.PayloadVersion},
                        {message.Payload}, {message.OccurredAt}, {message.ReceivedAt}, 'PENDING', 0)
                ON CONFLICT (event_id) DO NOTHING
                """, cancellationToken) == 1;
        throw new NotSupportedException("A supported relational provider is required.");
    }

    public void Append(OutboxMessage message)
    {
        if (message.Status != OutboxStatus.PENDING) throw new ArgumentException("Only pending events can be appended.");
        db.OutboxMessages.Add(message);
    }

    // Retrieval is not a claim. Future concurrent dispatch requires verified exclusive locking.
    public async Task<IReadOnlyList<OutboxMessage>> GetUnpublishedAsync(int limit, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        return await db.OutboxMessages.Where(x => x.Status == OutboxStatus.PENDING || x.Status == OutboxStatus.FAILED)
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.EventId).Take(limit).ToListAsync(cancellationToken);
    }
}
