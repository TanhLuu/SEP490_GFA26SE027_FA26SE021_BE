using BizConnect.Storage;
using MediatR;
using BizConnect.PlatformTenant.Domain.Entities;

using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantBrandingImageRules;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetPublicTenantBrandingImage;
public sealed class GetPublicTenantBrandingImageQueryHandler(ITenantWorkspaceStore repository, IPrivateFileStorage storage) : IRequestHandler<GetPublicTenantBrandingImageQuery, TenantBrandingImage>
{
    public async Task<TenantBrandingImage> Handle(GetPublicTenantBrandingImageQuery message, CancellationToken ct)
    {
        string subdomain = message.Subdomain;
        bool favicon = message.Favicon;
        var label = subdomain.Trim().ToLowerInvariant();
        return await ReadAsync(await repository.PublicBrandingAsync(label, ct), favicon, ct);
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
