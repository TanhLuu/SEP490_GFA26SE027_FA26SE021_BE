using BizConnect.Storage;
using MediatR;
using BizConnect.PlatformTenant.Domain.Entities;

using Microsoft.Extensions.Logging;

using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantBrandingImageRules;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UploadTenantBrandingImage;
public sealed class UploadTenantBrandingImageCommandHandler(ITenantWorkspaceStore repository, ITenantAccessAuthorizer access, ITenantOperationalGate gate, ICurrentAccount account, IPrivateFileStorage storage, TimeProvider clock, ILogger<UploadTenantBrandingImageCommandHandler> logger, TenantWorkspaceActions tenantWorkspaceActions) : IRequestHandler<UploadTenantBrandingImageCommand, TenantBrandingResponse>
{
    public async Task<TenantBrandingResponse> Handle(UploadTenantBrandingImageCommand message, CancellationToken ct)
    {
        Guid tenantId = message.TenantId;
        bool favicon = message.Favicon;
        byte[] content = message.Content;
        DateTimeOffset? expectedUpdatedAt = message.ExpectedUpdatedAt;
        await AuthorizeWriteAsync(tenantId, ct);
        if (expectedUpdatedAt is null)
            throw new ApplicationValidationException("Vui lòng tải lại nhận diện hiệp hội trước khi lưu ảnh.", "BRANDING_VERSION_REQUIRED");
        var type = ContentType(content, favicon);
        var kind = Kind(favicon);
        StoredPrivateFile stored;
        try
        {
            stored = await storage.PutAsync(kind, tenantId, Guid.NewGuid(), content, ct);
        }
        catch (IOException error)
        {
            throw new ServiceUnavailableException("Không thể lưu ảnh. Vui lòng thử lại sau.", error);
        }

        (TenantBranding Branding, string? PreviousKey) result;
        try
        {
            result = await tenantWorkspaceActions.SetWorkspaceImageAsync(tenantId, favicon, stored.ObjectKey, type, stored.ChecksumSha256, stored.Size, account.AccountId!.Value, clock.GetUtcNow(), expectedUpdatedAt, ct);
        }
        catch
        {
            // A failed commit response can be ambiguous. Never remove an object the DB may already reference.
            try
            {
                var current = WorkspacePersistenceRules.Required(await repository.ReadAsync(tenantId, false, CancellationToken.None), tenantId).Branding;
                if ((favicon ? current?.FaviconObjectKey : current?.LogoObjectKey) != stored.ObjectKey)
                    await CleanupAsync(kind, tenantId, stored.ObjectKey);
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "Retaining branding object after an uncertain database write for tenant {TenantId}.", tenantId);
            }

            throw;
        }

        // Never turn a committed update into a reported failure because old-object cleanup failed.
        await CleanupAsync(kind, tenantId, result.PreviousKey);
        return TenantBrandingResponse.From(result.Branding);
    }

    private async Task AuthorizeWriteAsync(Guid tenantId, CancellationToken ct)
    {
        try
        {
            access.EnsureTenantAccess(tenantId, TenantPermissions.BrandingUpdate);
            if (account.AccountId is null)
                throw new ForbiddenException("Vui lòng đăng nhập để cập nhật ảnh hiệp hội.");
            await gate.EnsureAsync(tenantId, clock.GetUtcNow(), ct);
        }
        catch (ForbiddenException)
        {
            throw new ForbiddenException("Bạn không có quyền cập nhật ảnh hoặc gói hiệp hội không còn hiệu lực.");
        }
        catch (ConflictException)
        {
            throw new ConflictException("Hiệp hội đang bị đình chỉ hoặc không còn hoạt động.", "BRANDING_TENANT_NOT_ACTIVE");
        }
        catch (NotFoundException)
        {
            throw new NotFoundException("Không tìm thấy hiệp hội.");
        }
    }

    private async Task CleanupAsync(string kind, Guid tenantId, string? key)
    {
        if (key is null)
            return;
        try
        {
            await storage.DeleteAsync(kind, tenantId, key, CancellationToken.None);
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Could not clean up replaced branding image for tenant {TenantId}.", tenantId);
        }
    }

    private async Task<TenantBrandingResponse> DeleteAsync(Guid tenantId, bool favicon, DateTimeOffset? expectedUpdatedAt, CancellationToken ct)
    {
        await AuthorizeWriteAsync(tenantId, ct);
        var result = await tenantWorkspaceActions.SetWorkspaceImageAsync(tenantId, favicon, null, null, null, null, account.AccountId!.Value, clock.GetUtcNow(), expectedUpdatedAt, ct);
        await CleanupAsync(Kind(favicon), tenantId, result.PreviousKey);
        return TenantBrandingResponse.From(result.Branding);
    }
}
