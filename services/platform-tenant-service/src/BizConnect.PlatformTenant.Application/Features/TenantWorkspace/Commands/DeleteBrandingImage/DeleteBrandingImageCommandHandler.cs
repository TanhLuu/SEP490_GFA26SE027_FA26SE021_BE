using System.Buffers.Binary;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.Storage;
using Microsoft.Extensions.Logging;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantBrandingImageRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.DeleteBrandingImage;
public sealed class DeleteBrandingImageCommandHandler(ITenantAccessAuthorizer access, ITenantOperationalGate gate, ICurrentAccount account, IPrivateFileStorage storage, TimeProvider clock, ILogger<DeleteBrandingImageCommandHandler> logger, ISender usecases) : IRequestHandler<DeleteBrandingImageCommand, TenantBrandingResponse>
{
    public async Task<TenantBrandingResponse> Handle(DeleteBrandingImageCommand message, CancellationToken token)
    {
        Guid tenantId = message.TenantId;
        bool favicon = message.Favicon;
        DateTimeOffset? expectedUpdatedAt = message.ExpectedUpdatedAt;
        CancellationToken ct = token;
        await AuthorizeWriteAsync(tenantId, ct);
        var result = await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SetWorkspaceImage.SetWorkspaceImageCommand(tenantId, favicon, null, null, null, null, account.AccountId!.Value, clock.GetUtcNow(), expectedUpdatedAt), ct);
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
