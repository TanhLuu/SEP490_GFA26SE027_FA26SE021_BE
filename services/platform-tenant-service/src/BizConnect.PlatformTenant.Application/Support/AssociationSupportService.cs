using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
namespace BizConnect.PlatformTenant.Application.Support;

public sealed class AssociationSupportService(IAssociationSupportInbox inbox, ISupportConversationRepository conversation,
    ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock)
{
    private Guid Actor(Guid tenant, bool write = false)
    {
        if (account.IsSuperAdmin || !account.Roles.Contains("ASSOCIATION_ADMIN")) throw new ForbiddenException("Association Admin is required.");
        access.EnsureTenantAccess(tenant, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
        return account.AccountId ?? throw new ForbiddenException("An authenticated administrator is required.");
    }
    public Task<PagedResponse<SupportRequestListItemResponse>> ListAsync(Guid tenant, int page, int size, CancellationToken ct)
    { Actor(tenant); return inbox.ListAsync(tenant, page, size, ct); }
    public async Task<SupportRequestResponse> GetAsync(Guid tenant, Guid id, CancellationToken ct)
    { Actor(tenant); return await inbox.GetAsync(tenant, id, ct) ?? throw new NotFoundException("Support request was not found."); }
    public async Task<SupportMessagePage> MessagesAsync(Guid tenant, Guid id, int page, int size, CancellationToken ct)
    {
        await GetAsync(tenant, id, ct);
        if (page < 1 || page > 10000 || size < 1 || size > 50) throw new ApplicationValidationException("Invalid pagination.");
        return await conversation.MessagesAsync(id, page, size, ct);
    }
    public async Task<SupportRequestResponse> ApplyAsync(Guid tenant, Guid id, string action, SupportReplyInput input, CancellationToken ct)
    {
        await GetAsync(tenant, id, ct); var actor = Actor(tenant, true);
        if (action is not ("START" or "REPLY" or "REQUEST_INFO" or "RESOLVE") || input.ClientRequestId == Guid.Empty || input.Version < 0
            || string.IsNullOrWhiteSpace(input.Body) || input.Body.Length > 8000 || input.AttachmentIds is { Count: > 3 }
            || input.AttachmentIds?.Distinct().Count() != input.AttachmentIds?.Count) throw new ApplicationValidationException("Invalid support reply.");
        return await conversation.ApplyAsync(null, id, actor, "AA", action, input, clock.GetUtcNow(), ct);
    }
    public async Task<SupportAttachmentView> UploadAsync(Guid tenant, Guid id, string name, string mediaType, byte[] content, CancellationToken ct)
    {
        await GetAsync(tenant, id, ct); var actor = Actor(tenant, true);
        if (content.Length is < 12 or > 2097152 || string.IsNullOrWhiteSpace(name) || name.Length > 200 || name.Any(char.IsControl) || !SupportImages.Valid(mediaType, content))
            throw new ApplicationValidationException("Invalid support image.");
        return await conversation.UploadAsync(null, id, actor, false, Path.GetFileName(name.Replace('\\','/')), mediaType, content, clock.GetUtcNow(), ct);
    }
    public async Task<SupportAttachmentFile> DownloadAsync(Guid tenant, Guid id, Guid attachment, CancellationToken ct)
    { await GetAsync(tenant, id, ct); return await conversation.DownloadAsync(id, attachment, Actor(tenant), ct); }
}
