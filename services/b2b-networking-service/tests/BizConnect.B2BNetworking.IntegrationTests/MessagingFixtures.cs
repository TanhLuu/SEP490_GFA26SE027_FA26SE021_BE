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
    public Dictionary<Guid, VerifiedUpload> Uploads { get; } = [];
    public bool FailPublish { get; set; }
    public bool InvalidOwnership { get; set; }
    public bool InvalidAccessExpiry { get; set; }
    public Func<Task>? DuringVerification { get; set; }
    public int Published { get; set; }
    public void Upload(Guid id, Guid account, Guid company) =>
        Uploads[id] = new(id, account, company, new("document.pdf", "private/verified/" + id.ToString("N"), "application/pdf", 1024, new string('a', 64)));
}
public sealed class TestPrivateAttachmentStore(B2BNetworkingDbContext db, MessagingTestState state) : IPrivateMessageAttachmentStore
{
    public async Task<IReadOnlyList<VerifiedUpload>> VerifyAsync(Guid account, Guid company, IReadOnlyList<Guid> uploads, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null) throw new InvalidOperationException("Storage called during transaction");
        if (uploads.Any(id => !state.Uploads.ContainsKey(id))) throw new RequestFailure(400, "UNVERIFIED_MESSAGE_ATTACHMENTS");
        IReadOnlyList<VerifiedUpload> result = uploads.Select(id => state.InvalidOwnership ?
            state.Uploads[id] with { OwnerAccountId = Guid.NewGuid() } : state.Uploads[id]).ToArray();
        if (state.DuringVerification is not null) await state.DuringVerification();
        return result;
    }
    public Task<AttachmentAccess> GetAccessAsync(VerifiedAttachment file, DateTimeOffset expiresAt, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null) throw new InvalidOperationException("Download inside transaction");
        return Task.FromResult(new AttachmentAccess(new Uri("https://private.test/download?token=test-only-short-lived"),
            state.InvalidAccessExpiry ? expiresAt.AddDays(1) : expiresAt));
    }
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
