using MediatR;
namespace BizConnect.B2BNetworking.Application.Messaging;

public sealed record GetConversationQuery(Guid CompanyId, Guid ConversationId) : IRequest<ConversationView>;
public sealed record GetConversationByConnectionQuery(Guid CompanyId, Guid ConnectionId) : IRequest<ConversationView>;
public sealed record GetMessagesQuery(Guid CompanyId, Guid ConversationId, int Page = 1, int PageSize = 20) : IRequest<PagedResult<MessageView>>;
public sealed record GetUnreadMessageCountQuery(Guid CompanyId) : IRequest<UnreadCountView>;
public sealed record GetAttachmentAccessQuery(Guid CompanyId, Guid AttachmentId) : IRequest<AttachmentAccess>;

public sealed class GetConversationHandler(ICurrentActor actor, IMessagingRepository repository) : IRequestHandler<GetConversationQuery, ConversationView>
{
    public async Task<ConversationView> Handle(GetConversationQuery r, CancellationToken ct)
    {
        MessagingAuthorization.Owner(actor, r.CompanyId);
        return ConversationView.From(await repository.GetConversationAsync(r.CompanyId, r.ConversationId, ct)
            ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND"));
    }
}
public sealed class GetConversationByConnectionHandler(ICurrentActor actor, IMessagingRepository repository) : IRequestHandler<GetConversationByConnectionQuery, ConversationView>
{
    public async Task<ConversationView> Handle(GetConversationByConnectionQuery r, CancellationToken ct)
    {
        MessagingAuthorization.Owner(actor, r.CompanyId);
        return ConversationView.From(await repository.FindByConnectionAsync(r.CompanyId, r.ConnectionId, ct)
            ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND"));
    }
}
public sealed class GetMessagesHandler(ICurrentActor actor, IMessagingRepository repository) : IRequestHandler<GetMessagesQuery, PagedResult<MessageView>>
{
    public async Task<PagedResult<MessageView>> Handle(GetMessagesQuery r, CancellationToken ct)
    {
        var account = MessagingAuthorization.Owner(actor, r.CompanyId);
        _ = new Pagination(r.Page, r.PageSize).Offset;
        _ = await repository.GetConversationAsync(r.CompanyId, r.ConversationId, ct) ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND");
        return await repository.ListAsync(r.ConversationId, account, r.Page, r.PageSize, ct);
    }
}
public sealed class GetUnreadMessageCountHandler(ICurrentActor actor, IMessagingRepository repository) : IRequestHandler<GetUnreadMessageCountQuery, UnreadCountView>
{
    public async Task<UnreadCountView> Handle(GetUnreadMessageCountQuery r, CancellationToken ct)
    {
        var account = MessagingAuthorization.Owner(actor, r.CompanyId);
        return new(await repository.UnreadAsync(r.CompanyId, account, ct));
    }
}
public sealed class GetAttachmentAccessHandler(ICurrentActor actor, IMessagingRepository repository,
    IPrivateMessageAttachmentStore store, MessagingLimits limits, IClock clock) : IRequestHandler<GetAttachmentAccessQuery, AttachmentAccess>
{
    public async Task<AttachmentAccess> Handle(GetAttachmentAccessQuery r, CancellationToken ct)
    {
        MessagingAuthorization.Owner(actor, r.CompanyId);
        var file = await repository.GetAccessibleAttachmentAsync(r.CompanyId, r.AttachmentId, ct)
            ?? throw new RequestFailure(404, "ATTACHMENT_NOT_FOUND");
        var maximum = clock.UtcNow.AddSeconds(limits.AccessLifetimeSeconds);
        var access = await store.GetAccessAsync(new Domain.VerifiedAttachment(file.FileName, file.ObjectKey, file.ContentType,
            file.FileSizeBytes, file.ChecksumSha256), maximum, ct);
        if (!access.Url.IsAbsoluteUri || access.Url.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(access.Url.UserInfo) ||
            access.ExpiresAt <= clock.UtcNow || access.ExpiresAt > maximum)
            throw new RequestFailure(503, "PRIVATE_ATTACHMENT_ACCESS_UNAVAILABLE");
        return access;
    }
}

