using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Common;

using BizConnect.PlatformTenant.API.Authentication;

using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.DeleteTenantBrandingImage;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UploadTenantBrandingImage;

using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}/branding")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TenantBrandingImagesController(IMediator mediator) : ControllerBase
{
    [HttpPost("logo"), RequestSizeLimit(TenantBrandingImageRules.LogoMaximumBytes + 65536)]
    public Task<TenantBrandingResponse> UploadLogo(Guid tenantId, IFormFile file, [FromForm] DateTimeOffset? expectedUpdatedAt, CancellationToken ct) => Upload(tenantId, false, file, expectedUpdatedAt, ct);
    [HttpPost("favicon"), RequestSizeLimit(TenantBrandingImageRules.FaviconMaximumBytes + 65536)]
    public Task<TenantBrandingResponse> UploadFavicon(Guid tenantId, IFormFile file, [FromForm] DateTimeOffset? expectedUpdatedAt, CancellationToken ct) => Upload(tenantId, true, file, expectedUpdatedAt, ct);
    [HttpDelete("logo")]
    public Task<TenantBrandingResponse> DeleteLogo(Guid tenantId, DeleteBrandingImageRequest input, CancellationToken ct) => mediator.Send(new DeleteTenantBrandingImageCommand(tenantId, false, input.ExpectedUpdatedAt), ct);
    [HttpDelete("favicon")]
    public Task<TenantBrandingResponse> DeleteFavicon(Guid tenantId, DeleteBrandingImageRequest input, CancellationToken ct) => mediator.Send(new DeleteTenantBrandingImageCommand(tenantId, true, input.ExpectedUpdatedAt), ct);
    private async Task<TenantBrandingResponse> Upload(Guid tenantId, bool favicon, IFormFile file, DateTimeOffset? expectedUpdatedAt, CancellationToken ct)
    {
        var maximum = favicon ? TenantBrandingImageRules.FaviconMaximumBytes : TenantBrandingImageRules.LogoMaximumBytes;
        if (file.Length < 1 || file.Length > maximum)
            throw new ApplicationValidationException(favicon ? "Favicon tối đa 512 KB." : "Logo tối đa 2 MB.", "BRANDING_IMAGE_SIZE_INVALID");
        await using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return await mediator.Send(new UploadTenantBrandingImageCommand(tenantId, favicon, stream.ToArray(), expectedUpdatedAt), ct);
    }
}
