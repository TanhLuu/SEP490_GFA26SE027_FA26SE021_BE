using System.Buffers.Binary;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.Storage;
using Microsoft.Extensions.Logging;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantBrandingImageRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UploadBrandingImage;
public sealed class UploadBrandingImageCommandHandler(ITenantWorkspaceStore repository, ITenantAccessAuthorizer access, ITenantOperationalGate gate, ICurrentAccount account, IPrivateFileStorage storage, TimeProvider clock, ILogger<UploadBrandingImageCommandHandler> logger, ISender usecases) : IRequestHandler<UploadBrandingImageCommand, TenantBrandingResponse>
{
    public async Task<TenantBrandingResponse> Handle(UploadBrandingImageCommand message, CancellationToken token)
    {
        Guid tenantId = message.TenantId;
        bool favicon = message.Favicon;
        byte[] content = message.Content;
        DateTimeOffset? expectedUpdatedAt = message.ExpectedUpdatedAt;
        CancellationToken ct = token;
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
            result = await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SetWorkspaceImage.SetWorkspaceImageCommand(tenantId, favicon, stored.ObjectKey, type, stored.ChecksumSha256, stored.Size, account.AccountId!.Value, clock.GetUtcNow(), expectedUpdatedAt), ct);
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
        var result = await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SetWorkspaceImage.SetWorkspaceImageCommand(tenantId, favicon, null, null, null, null, account.AccountId!.Value, clock.GetUtcNow(), expectedUpdatedAt), ct);
        await CleanupAsync(Kind(favicon), tenantId, result.PreviousKey);
        return TenantBrandingResponse.From(result.Branding);
    }
}
