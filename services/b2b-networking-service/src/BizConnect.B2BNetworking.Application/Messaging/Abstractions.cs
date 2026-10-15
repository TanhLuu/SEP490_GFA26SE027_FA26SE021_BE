using System.Security.Claims;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Networking;

namespace BizConnect.B2BNetworking.Application.Messaging;

public sealed class MessagingLimits
{
    public int MaxContentCharacters { get; set; } = 10_000;
    public int MaxAttachments { get; set; } = 5;
    public long MaxAttachmentBytes { get; set; } = 10 * 1024 * 1024;
    public int AccessLifetimeSeconds { get; set; } = 300;
    public void Validate()
    {
        if (MaxContentCharacters is < 1 or > 1_000_000 || MaxAttachments is < 1 or > 100 ||
            MaxAttachmentBytes < 1 || AccessLifetimeSeconds is < 1 or > 900)
            throw new InvalidOperationException("Invalid messaging implementation guardrails.");
    }
}
public sealed record VerifiedUpload(Guid UploadId, Guid OwnerAccountId, Guid OwnerCompanyId, VerifiedAttachment Metadata);
public sealed record AttachmentAccess(Uri Url, DateTimeOffset ExpiresAt);
public interface IPrivateMessageAttachmentStore
{
    Task<IReadOnlyList<VerifiedUpload>> VerifyAsync(Guid account, Guid company, IReadOnlyList<Guid> uploads, CancellationToken ct);
    Task<AttachmentAccess> GetAccessAsync(VerifiedAttachment file, DateTimeOffset expiresAt, CancellationToken ct);
}
public sealed class DeferredPrivateMessageAttachmentStore : IPrivateMessageAttachmentStore
{
    public Task<IReadOnlyList<VerifiedUpload>> VerifyAsync(Guid account, Guid company, IReadOnlyList<Guid> uploads, CancellationToken ct) =>
        throw new RequestFailure(503, "MESSAGE_ATTACHMENT_STORAGE_DEFERRED");
    public Task<AttachmentAccess> GetAccessAsync(VerifiedAttachment file, DateTimeOffset expiresAt, CancellationToken ct) =>
        throw new RequestFailure(503, "MESSAGE_ATTACHMENT_STORAGE_DEFERRED");
}
public interface IRealtimeMessagePublisher { Task PublishAsync(MessageView message, CancellationToken ct); }
public interface IRealtimeDeliveryDiagnostics { void Failed(Guid messageId, Guid conversationId); }
public interface IRealtimeActorMapper { ICurrentActor Map(ClaimsPrincipal? principal); }
public interface IMessagingUnitOfWork { Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct); }
public sealed record ConversationView(Guid ConversationId, Guid ConnectionId, Guid CompanyAId, Guid CompanyBId,
    string Status, DateTimeOffset CreatedAt)
{
    public static ConversationView From(Conversation c) => new(c.ConversationId, c.ConnectionId, c.CompanyAId, c.CompanyBId, c.Status, c.CreatedAt);
}
public sealed record AttachmentView(Guid MessageAttachmentId, string FileName, string ContentType, long FileSizeBytes, string ChecksumSha256)
{
    public static AttachmentView From(MessageAttachment a) => new(a.MessageAttachmentId, a.FileName, a.ContentType, a.FileSizeBytes, a.ChecksumSha256);
}
public sealed record ReceiptView(DateTimeOffset? DeliveredAt, DateTimeOffset? ReadAt);
public sealed record MessageView(Guid MessageId, Guid ConversationId, Guid SenderAccountId, Guid SenderCompanyId,
    string MessageType, string? Content, Guid? ReplyToMessageId, DateTimeOffset SentAt, DateTimeOffset? EditedAt,
    DateTimeOffset? DeletedAt, IReadOnlyList<AttachmentView> Attachments, ReceiptView? OwnReceipt, ReceiptView? PartnerReceipt = null, string? SenderName = null)
{
    public static MessageView From(Message m, IReadOnlyList<AttachmentView> files, ReceiptView? receipt = null, ReceiptView? partnerReceipt = null) =>
        new(m.MessageId, m.ConversationId, m.SenderAccountId, m.SenderCompanyId, m.MessageType,
            m.DeletedAt is null ? m.Content : null, m.ReplyToMessageId, m.SentAt, m.EditedAt, m.DeletedAt,
            m.DeletedAt is null ? files : [], receipt, m.DeletedAt is null ? partnerReceipt : null);
}
public sealed record UnreadCountView(int Count);
public sealed record ConversationRelationship(Conversation Conversation, Guid ParentCompanyAId, Guid ParentCompanyBId, string ConnectionStatus);
public interface IMessagingRepository
{
    Task<Conversation?> GetConversationAsync(Guid company, Guid id, CancellationToken ct);
    Task<ConversationRelationship?> GetRelationshipAsync(Guid company, Guid id, CancellationToken ct);
    Task<Conversation?> FindByConnectionAsync(Guid company, Guid connection, CancellationToken ct);
    void Add(Conversation conversation);
    void Add(Message message);
    void Add(MessageAttachment attachment);
    Task<Message?> GetMessageAsync(Guid conversation, Guid message, CancellationToken ct);
    Task<MessageReceipt?> GetReceiptAsync(Guid message, Guid account, CancellationToken ct);
    void Add(MessageReceipt receipt);
    Task<PagedResult<MessageView>> ListAsync(Guid conversation, Guid account, int page, int size, CancellationToken ct);
    Task<int> UnreadAsync(Guid company, Guid account, CancellationToken ct);
    Task<MessageAttachment?> GetAccessibleAttachmentAsync(Guid company, Guid id, CancellationToken ct);
    Task CloseByConnectionAsync(Guid connection, CancellationToken ct);
}
public static class MessagingAuthorization
{
    public static Guid Owner(ICurrentActor actor, Guid company)
    {
        if (actor.AccountId is null || actor.AccountId == Guid.Empty) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (company == Guid.Empty) throw new RequestFailure(400, "INVALID_COMPANY");
        if (actor.Role != "BUSINESS_OWNER" || actor.ScopeType != "COMPANY" || actor.CompanyId != company)
            throw new RequestFailure(403, "PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED");
        return actor.AccountId.Value;
    }
}
public static class MessagingExecution
{
    public static async Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        try { return await action(); }
        catch (MessagingRuleViolation e) { throw new RequestFailure(e.Conflict ? 409 : 400, e.Message); }
    }
}
public sealed class RealtimeConversationAccess(IMessagingRepository repository, IB2BPackageAccess package)
{
    public async Task RequireAsync(ICurrentActor actor, Guid conversation, CancellationToken ct)
    {
        var company = actor.CompanyId ?? Guid.Empty;
        MessagingAuthorization.Owner(actor, company);
        await package.RequireConversationAsync(company, conversation, ct);
        var current = await repository.GetRelationshipAsync(company, conversation, ct) ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND");
        var c = current.Conversation;
        if (c.CompanyAId != current.ParentCompanyAId || c.CompanyBId != current.ParentCompanyBId ||
            c.Status != "ACTIVE" || current.ConnectionStatus != "CONNECTED") throw new RequestFailure(409, "MESSAGING_RELATIONSHIP_NOT_ACTIVE");
    }
}
public sealed record MessageSentV1(Guid MessageId, Guid ConversationId, Guid SenderCompanyId, Guid RecipientCompanyId, DateTimeOffset SentAt);
