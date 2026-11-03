

using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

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
