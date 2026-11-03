using System.Buffers.Binary;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.Storage;
using Microsoft.Extensions.Logging;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantBrandingImageRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetBrandingImage;
public sealed class GetBrandingImageQueryHandler(ITenantWorkspaceStore repository, ITenantAccessAuthorizer access, IPrivateFileStorage storage) : IRequestHandler<GetBrandingImageQuery, TenantBrandingImage>
{
    public async Task<TenantBrandingImage> Handle(GetBrandingImageQuery message, CancellationToken token)
    {
        Guid tenantId = message.TenantId;
        bool favicon = message.Favicon;
        CancellationToken ct = token;
        access.EnsureTenantAccess(tenantId, TenantPermissions.BrandingRead);
        return await ReadAsync(WorkspacePersistenceRules.Required(await repository.ReadAsync(tenantId, false, ct), tenantId).Branding, favicon, ct);
    }

    private async Task<TenantBrandingImage> ReadAsync(TenantBranding? branding, bool favicon, CancellationToken ct)
    {
        var key = favicon ? branding?.FaviconObjectKey : branding?.LogoObjectKey;
        var checksum = favicon ? branding?.FaviconChecksum : branding?.LogoChecksum;
        var type = favicon ? branding?.FaviconContentType : branding?.LogoContentType;
        var size = favicon ? branding?.FaviconSize : branding?.LogoSize;
        if (branding is null || key is null || checksum is null || type is null || size is null)
            throw new NotFoundException("Hiệp hội chưa có ảnh này hoặc không còn hoạt động.");
        try
        {
            return new(await storage.ReadAsync(Kind(favicon), branding.TenantId, key, checksum, size.Value, ct), type, checksum);
        }
        catch (PrivateFileException)
        {
            throw new NotFoundException("Không tìm thấy ảnh hiệp hội.");
        }
    }
}
