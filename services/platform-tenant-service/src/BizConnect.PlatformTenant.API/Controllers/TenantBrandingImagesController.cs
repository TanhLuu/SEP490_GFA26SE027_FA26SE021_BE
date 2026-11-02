using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.DeleteBrandingImage;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UploadBrandingImage;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetBrandingImage;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
public sealed record DeleteBrandingImageRequest(DateTimeOffset? ExpectedUpdatedAt);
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
    public Task<TenantBrandingResponse> DeleteLogo(Guid tenantId, DeleteBrandingImageRequest input, CancellationToken ct) => mediator.Send(new DeleteBrandingImageCommand(tenantId, false, input.ExpectedUpdatedAt), ct);
    [HttpDelete("favicon")]
    public Task<TenantBrandingResponse> DeleteFavicon(Guid tenantId, DeleteBrandingImageRequest input, CancellationToken ct) => mediator.Send(new DeleteBrandingImageCommand(tenantId, true, input.ExpectedUpdatedAt), ct);
    private async Task<TenantBrandingResponse> Upload(Guid tenantId, bool favicon, IFormFile file, DateTimeOffset? expectedUpdatedAt, CancellationToken ct)
    {
        var maximum = favicon ? TenantBrandingImageRules.FaviconMaximumBytes : TenantBrandingImageRules.LogoMaximumBytes;
        if (file.Length < 1 || file.Length > maximum)
            throw new ApplicationValidationException(favicon ? "Favicon tối đa 512 KB." : "Logo tối đa 2 MB.", "BRANDING_IMAGE_SIZE_INVALID");
        await using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return await mediator.Send(new UploadBrandingImageCommand(tenantId, favicon, stream.ToArray(), expectedUpdatedAt), ct);
    }
}

/// <summary>Private preview also works before a subdomain is assigned, and for the platform administrator.</summary>
[ApiController]
[Route("api/tenants/{tenantId:guid}/branding")]
[Authorize(Policy = AuthorizationPolicies.Authenticated)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TenantBrandingImageViewsController(IMediator mediator) : ControllerBase
{
    [HttpGet("logo/view")]
    public async Task<IActionResult> Logo(Guid tenantId, CancellationToken ct) => BrandingImageFiles.View(this, await mediator.Send(new GetBrandingImageQuery(tenantId, false), ct), false);
    [HttpGet("favicon/view")]
    public async Task<IActionResult> Favicon(Guid tenantId, CancellationToken ct) => BrandingImageFiles.View(this, await mediator.Send(new GetBrandingImageQuery(tenantId, true), ct), false);
}

public static class BrandingImageFiles
{
    public static IActionResult View(ControllerBase controller, TenantBrandingImage image, bool isPublic)
    {
        var etag = $"\"{image.Checksum}\"";
        controller.Response.Headers.XContentTypeOptions = "nosniff";
        controller.Response.Headers.CacheControl = isPublic ? "public, max-age=3600" : "private, no-store";
        controller.Response.Headers.ETag = etag;
        if (controller.Request.GetTypedHeaders().IfNoneMatch?.Any(x => x.Tag.Value == etag || x.Tag.Value == "*") == true)
            return controller.StatusCode(StatusCodes.Status304NotModified);
        return controller.File(image.Content, image.ContentType);
    }
}
