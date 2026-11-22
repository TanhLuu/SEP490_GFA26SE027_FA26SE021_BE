using BizConnect.Storage;
using MediatR;

using Microsoft.Extensions.Logging;

using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantBrandingImageRules;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.DeleteTenantBrandingImage;
public sealed class DeleteTenantBrandingImageCommandHandler(ITenantAccessAuthorizer access, ITenantOperationalGate gate, ICurrentAccount account, IPrivateFileStorage storage, TimeProvider clock, ILogger<DeleteTenantBrandingImageCommandHandler> logger, TenantWorkspaceActions tenantWorkspaceActions) : IRequestHandler<DeleteTenantBrandingImageCommand, TenantBrandingResponse>
{
    public async Task<TenantBrandingResponse> Handle(DeleteTenantBrandingImageCommand message, CancellationToken ct)
    {
        Guid tenantId = message.TenantId;
        bool favicon = message.Favicon;
        DateTimeOffset? expectedUpdatedAt = message.ExpectedUpdatedAt;
        await AuthorizeWriteAsync(tenantId, ct);
        var result = await tenantWorkspaceActions.SetWorkspaceImageAsync(tenantId, favicon, null, null, null, null, account.AccountId!.Value, clock.GetUtcNow(), expectedUpdatedAt, ct);
        await CleanupAsync(Kind(favicon), tenantId, result.PreviousKey);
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
}
