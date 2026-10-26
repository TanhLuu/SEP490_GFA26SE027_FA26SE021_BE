using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;

namespace BizConnect.PlatformTenant.Application.Support;

public sealed class SupportConversationService(ISupportConversationRepository repository, ISupportService support,
    ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock)
{
    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
    private async Task AuthorizeAsync(Guid? tenant, Guid request, bool write, CancellationToken ct)
    {
        if (tenant is { } id)
        {
            if (account.IsSuperAdmin) throw new ForbiddenException("Use the platform support workspace.");
            access.EnsureTenantAccess(id, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
            await support.GetTenantRequestAsync(id, request, ct);
        }
        else
        {
            if (!account.IsSuperAdmin) throw new ForbiddenException("Super Admin is required.");
            await support.GetByIdAsync(request, ct);
        }
    }
    public async Task<SupportMessagePage> MessagesAsync(Guid? tenant, Guid request, int page, int size, CancellationToken ct)
    {
        await AuthorizeAsync(tenant, request, false, ct);
        if (page is < 1 or > 10000 || size is < 1 or > 50) throw new ApplicationValidationException("Invalid message pagination.");
        return await repository.MessagesAsync(request, page, size, ct);
    }
    public async Task<SupportRequestResponse> ApplyAsync(Guid? tenant, Guid request, string action, SupportReplyInput input, CancellationToken ct)
    {
        await AuthorizeAsync(tenant, request, true, ct);
        var allowed = tenant is null ? new[] { "REPLY", "RESOLVE" } : new[] { "REPLY", "REOPEN" };
        if (!allowed.Contains(action) || input.ClientRequestId == Guid.Empty || input.Version < 0
            || string.IsNullOrWhiteSpace(input.Body) || input.Body.Length > 8000
            || input.AttachmentIds is { Count: > 3 } || input.AttachmentIds?.Distinct().Count() != input.AttachmentIds?.Count)
            throw new ApplicationValidationException("Invalid support reply.");
        return await repository.ApplyAsync(tenant, request, Actor, tenant is null ? "SA" : "AA", action, input, clock.GetUtcNow(), ct);
    }
    public async Task<SupportAttachmentView> UploadAsync(Guid? tenant, Guid request, string name, string mediaType, byte[] content, CancellationToken ct)
    {
        await AuthorizeAsync(tenant, request, true, ct);
        var file = SupportFiles.Normalize(new(name, mediaType, content));
        return await repository.UploadAsync(tenant, request, Actor, tenant is not null, file.FileName, file.ContentType, file.Content, clock.GetUtcNow(), ct);
    }
    public async Task<SupportAttachmentFile> DownloadAsync(Guid? tenant, Guid request, Guid attachment, CancellationToken ct)
    {
        await AuthorizeAsync(tenant, request, false, ct);
        return await repository.DownloadAsync(request, attachment, Actor, ct);
    }
}
