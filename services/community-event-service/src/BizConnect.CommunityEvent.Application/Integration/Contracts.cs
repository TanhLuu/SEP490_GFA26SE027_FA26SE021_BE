using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.Integration;

public interface IInboxRepository
{
    // False means already received: caller MUST NOT execute side effects.
    Task<bool> ReceiveAsync(InboxMessage message, CancellationToken cancellationToken = default);
    Task<InboxMessage?> FindAsync(Guid eventId, CancellationToken cancellationToken = default);
}

public interface IOutboxRepository
{
    // Tracks only; commit together with business changes through the shared unit of work.
    void Append(OutboxMessage message);
    Task<IReadOnlyList<OutboxMessage>> GetUnpublishedAsync(int limit, CancellationToken cancellationToken = default);
}

public interface ICommunityUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
