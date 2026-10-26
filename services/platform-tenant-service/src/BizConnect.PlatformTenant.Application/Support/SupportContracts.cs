using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Support;

public static class SupportAccessScopes
{
    public const string TenantProfileRead = "TENANT_PROFILE_READ";
    public const string TenantSupportDiagnostics = "TENANT_SUPPORT_DIAGNOSTICS";

    public static bool IsSupported(string scopeCode) => scopeCode is
        TenantProfileRead or TenantSupportDiagnostics;
}

public sealed record CreateSupportRequest(
    string Category,
    string Subject,
    string Description, Guid? RecipientTenantId = null, Guid? RelatedObjectId = null,
    string? SourceScreen = null, DateTimeOffset? OccurredAt = null);

public sealed record CreateSupportAccessGrantRequest(
    Guid GrantedToAccountId,
    string ScopeCode,
    string Reason,
    DateTimeOffset ExpiresAt);

public sealed record SupportAccessGrantResponse(
    Guid GrantId,
    Guid SupportRequestId,
    Guid GrantedToAccountId,
    string ScopeCode,
    string Reason,
    DateTimeOffset GrantedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt);

public sealed record SupportRequestResponse(
    Guid SupportRequestId,
    Guid? TenantId,
    Guid RequesterAccountId,
    string Category,
    string Subject,
    string Description,
    SupportRequestStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt,
    IReadOnlyCollection<SupportAccessGrantResponse> AccessGrants,
    long Version = 0, string? ResolutionText = null, DateTimeOffset? AutoCloseAt = null,
    DateTimeOffset? ReminderSentAt = null, DateTimeOffset? ClosedAt = null, string? ClosureReason = null,
    Guid? RequesterCompanyId = null, Guid? RecipientTenantId = null, string? RecipientName = null,
    Guid? RelatedObjectId = null, string? SourceScreen = null, DateTimeOffset? OccurredAt = null)
{
    public SupportChannel Channel => SupportRouting.Channel(RequesterCompanyId, RecipientTenantId);
    public string CategoryLabel => SupportIssueCatalog.Label(Category);
};

public sealed record SupportReplyInput(Guid ClientRequestId, long Version, string Body, IReadOnlyList<Guid>? AttachmentIds = null);
public sealed record SupportConfirmInput(Guid ClientRequestId, long Version);
public sealed record SupportAttachmentView(Guid AttachmentId, string FileName, string ContentType);
public sealed record SupportMessageView(Guid MessageId, Guid? AuthorAccountId, string AuthorRole, string Kind,
    string Body, DateTimeOffset CreatedAt, IReadOnlyList<SupportAttachmentView> Attachments);
public sealed record SupportMessagePage(IReadOnlyList<SupportMessageView> Items, int Page, int PageSize, int Total);
public sealed record SupportAttachmentFile(string FileName, string ContentType, byte[] Content);

public interface ISupportConversationRepository
{
    Task<SupportRequestResponse> StartAsync(Guid requestId, Guid actorId, DateTimeOffset now, CancellationToken ct);
    /// <summary>Requester-side cancel; <paramref name="tenantId"/> is null for a company request (scope already checked).</summary>
    Task<SupportRequestResponse> CancelAsync(Guid? tenantId, Guid requestId, Guid actorId, string role, DateTimeOffset now, CancellationToken ct);
    Task<SupportMessagePage> MessagesAsync(Guid requestId, int page, int pageSize, CancellationToken ct);
    Task<SupportRequestResponse> ApplyAsync(Guid? tenantId, Guid requestId, Guid actorId, string role,
        string action, SupportReplyInput input, DateTimeOffset now, CancellationToken ct);
    Task<SupportAttachmentView> UploadAsync(Guid? tenantId, Guid requestId, Guid actorId, bool requester, string fileName, string contentType, byte[] content, DateTimeOffset now, CancellationToken ct);
    Task<SupportAttachmentFile> DownloadAsync(Guid requestId, Guid attachmentId, Guid actorId, CancellationToken ct);
    Task<int> MaintainAsync(DateTimeOffset now, CancellationToken ct);
}
