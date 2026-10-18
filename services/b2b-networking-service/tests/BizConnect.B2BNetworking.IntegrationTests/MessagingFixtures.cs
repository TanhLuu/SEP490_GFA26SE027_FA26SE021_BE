using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Messaging;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Infrastructure.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace BizConnect.B2BNetworking.IntegrationTests;

// Only the integration fixture registers these synthetic storage/publisher controls.
public sealed class MessagingTestState
{
    public bool FailPublish { get; set; }
    public int Published { get; set; }
}
public sealed class TestRealtimePublisher(B2BNetworkingDbContext db, IHubContext<B2BMessagesHub> hub, MessagingTestState state) : IRealtimeMessagePublisher
{
    public async Task PublishAsync(MessageView message, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null || !db.Messages.Any(m => m.MessageId == message.MessageId))
            throw new InvalidOperationException("Realtime before commit");
        if (state.FailPublish) throw new InvalidOperationException("Synthetic transport failure");
        await new SignalRMessagePublisher(hub).PublishAsync(message, ct); state.Published++;
    }
}
