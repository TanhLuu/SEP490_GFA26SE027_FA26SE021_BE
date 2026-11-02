using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class OutboxStore(CommunityEventDbContext db) : IOutboxStore
{
    public void Append(OutboxMessage message) => db.OutboxMessages.Add(message);
}
