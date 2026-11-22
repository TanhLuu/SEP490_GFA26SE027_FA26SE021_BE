

using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;

using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

public static class ChangeRequestFiles
{
    /// <summary>Inline preview in a sandbox (only PDF and images are ever stored).</summary>
    public static IActionResult Preview(ControllerBase controller, TenantChangeAttachmentFile file)
    {
        var headers = controller.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        headers.ContentDisposition = "inline";
        return controller.File(file.Content, file.ContentType);
    }
}
