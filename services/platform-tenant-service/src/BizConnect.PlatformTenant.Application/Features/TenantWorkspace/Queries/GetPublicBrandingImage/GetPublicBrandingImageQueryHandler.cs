using System.Buffers.Binary;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.Storage;
using Microsoft.Extensions.Logging;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantBrandingImageRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetPublicBrandingImage;
public sealed class GetPublicBrandingImageQueryHandler(ITenantWorkspaceStore repository, IPrivateFileStorage storage) : IRequestHandler<GetPublicBrandingImageQuery, TenantBrandingImage>
{
    public async Task<TenantBrandingImage> Handle(GetPublicBrandingImageQuery message, CancellationToken token)
    {
        string subdomain = message.Subdomain;
        bool favicon = message.Favicon;
        CancellationToken ct = token;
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
            throw new NotFoundException("Hiá»‡p há»™i chÆ°a cÃ³ áº£nh nÃ y hoáº·c khÃ´ng cÃ²n hoáº¡t Ä‘á»™ng.");
        try
        {
            return new(await storage.ReadAsync(Kind(favicon), branding.TenantId, key, checksum, size.Value, ct), type, checksum);
        }
        catch (PrivateFileException)
        {
            throw new NotFoundException("KhÃ´ng tÃ¬m tháº¥y áº£nh hiá»‡p há»™i.");
        }
    }
}
