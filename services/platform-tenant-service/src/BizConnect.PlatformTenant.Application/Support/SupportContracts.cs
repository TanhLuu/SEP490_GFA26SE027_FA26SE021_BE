using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Support;

public sealed record CreateSupportRequest(string Subject, string Description, Guid? RecipientTenantId = null)
{
    // Populated only by the multipart endpoint; JSON callers cannot supply embedded file data.
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<SupportAttachmentFile> Files { get; init; } = [];
}

public sealed record SupportRequestResponse(Guid SupportRequestId, Guid? TenantId, Guid RequesterAccountId,
    string Subject, string Description, SupportRequestStatus Status, DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt, long Version = 0, string? ResolutionText = null,
    Guid? RequesterCompanyId = null, Guid? RecipientTenantId = null, string? RecipientName = null)
{
    public SupportChannel Channel => RequesterCompanyId is null ? SupportChannel.AA_TO_SA
        : RecipientTenantId is null ? SupportChannel.BUSINESS_TO_SA : SupportChannel.BUSINESS_TO_AA;
}

public sealed record SupportReplyInput(Guid ClientRequestId, long Version, string Body, IReadOnlyList<Guid>? AttachmentIds = null);
public sealed record SupportAttachmentView(Guid AttachmentId, string FileName, string ContentType);
public sealed record SupportMessageView(Guid MessageId, Guid? AuthorAccountId, string AuthorRole, string Kind,
    string Body, DateTimeOffset CreatedAt, IReadOnlyList<SupportAttachmentView> Attachments);
public sealed record SupportMessagePage(IReadOnlyList<SupportMessageView> Items, int Page, int PageSize, int Total);
public sealed record SupportAttachmentFile(string FileName, string ContentType, byte[] Content);

public interface ISupportConversationRepository
{
    Task<SupportMessagePage> MessagesAsync(Guid requestId, int page, int pageSize, CancellationToken ct);
    Task<SupportRequestResponse> ApplyAsync(Guid? tenantId, Guid requestId, Guid actorId, string role,
        string action, SupportReplyInput input, DateTimeOffset now, CancellationToken ct);
    Task<SupportAttachmentView> UploadAsync(Guid? tenantId, Guid requestId, Guid actorId, bool requester,
        string fileName, string contentType, byte[] content, DateTimeOffset now, CancellationToken ct);
    Task<SupportAttachmentFile> DownloadAsync(Guid requestId, Guid attachmentId, Guid actorId, CancellationToken ct);
    Task<int> CleanupAttachmentsAsync(DateTimeOffset now, CancellationToken ct);
}
