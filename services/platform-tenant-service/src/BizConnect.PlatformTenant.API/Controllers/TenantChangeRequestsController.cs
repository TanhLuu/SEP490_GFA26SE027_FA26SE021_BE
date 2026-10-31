using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>The association asks the platform to change its verified identity and contact values.</summary>
[ApiController]
[Route("api/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantChangeRequestsController(TenantChangeRequestService service) : ControllerBase
{
    [HttpGet("change-requests")]
    public Task<IReadOnlyList<TenantChangeRequestView>> List(Guid tenantId, CancellationToken ct) => service.ListAsync(tenantId, ct);

    [HttpGet("change-requests/{requestId:guid}")]
    public Task<TenantChangeRequestView> Get(Guid tenantId, Guid requestId, CancellationToken ct) => service.GetAsync(tenantId, requestId, ct);

    [HttpPost("change-requests"), RequestSizeLimit(65536)]
    public async Task<ActionResult<TenantChangeRequestView>> Create(Guid tenantId, TenantChangeRequestInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await service.CreateAsync(tenantId, input, ct));

    [HttpPut("change-requests/{requestId:guid}"), RequestSizeLimit(65536)]
    public Task<TenantChangeRequestView> Update(Guid tenantId, Guid requestId, TenantChangeRequestUpdate input, CancellationToken ct) =>
        service.UpdateAsync(tenantId, requestId, input, ct);

    [HttpPost("change-requests/{requestId:guid}/submit")]
    public Task<TenantChangeRequestView> Submit(Guid tenantId, Guid requestId, TenantChangeVersion input, CancellationToken ct) =>
        service.SubmitAsync(tenantId, requestId, input, ct);

    [HttpPost("change-requests/{requestId:guid}/recall")]
    public Task<TenantChangeRequestView> Recall(Guid tenantId, Guid requestId, TenantChangeVersion input, CancellationToken ct) =>
        service.RecallAsync(tenantId, requestId, input, ct);

    [HttpPost("change-requests/{requestId:guid}/cancel")]
    public Task<TenantChangeRequestView> Cancel(Guid tenantId, Guid requestId, TenantChangeVersion input, CancellationToken ct) =>
        service.CancelAsync(tenantId, requestId, input, ct);

    [HttpPost("change-requests/{requestId:guid}/attachments"), RequestSizeLimit(5_400_000)]
    public async Task<TenantChangeAttachmentInfo> Upload(Guid tenantId, Guid requestId, [FromForm] long version, IFormFile file, CancellationToken ct,
        [FromForm] string? documentType = null)
    {
        if (file.Length > TenantChangeRequestService.MaximumAttachmentBytes)
            throw new ApplicationValidationException("Attachment must be at most 5 MB.", "ATTACHMENT_INVALID");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return await service.UploadAsync(tenantId, requestId, version, file.FileName, file.ContentType, stream.ToArray(), ct, documentType);
    }

    [HttpDelete("change-requests/{requestId:guid}/attachments/{attachmentId:guid}")]
    public async Task<IActionResult> DeleteAttachment(Guid tenantId, Guid requestId, Guid attachmentId, [FromBody] TenantChangeVersion input,
        CancellationToken ct)
    {
        await service.DeleteAttachmentAsync(tenantId, requestId, attachmentId, input.Version, ct);
        return NoContent();
    }

    [HttpGet("change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view")]
    public async Task<IActionResult> View(Guid tenantId, Guid requestId, Guid attachmentId, CancellationToken ct) =>
        ChangeRequestFiles.Preview(this, await service.DownloadAsync(tenantId, requestId, attachmentId, ct));

    [HttpGet("profile-changes")]
    public Task<IReadOnlyList<TenantProfileChangeView>> ProfileChanges(Guid tenantId, CancellationToken ct) =>
        service.ProfileChangesAsync(tenantId, false, ct);

    [HttpGet("change-requests/document-types")]
    public Task<IReadOnlyList<AssociationDocumentType>> DocumentTypes(Guid tenantId, CancellationToken ct) =>
        service.DocumentTypesAsync(tenantId, ct);
}

/// <summary>The platform's review of association change requests (Super Admin).</summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantChangeRequestsController(TenantChangeRequestService service) : ControllerBase
{
    [HttpGet("api/admin/tenant-change-requests")]
    public Task<IReadOnlyList<TenantChangeRequestView>> Queue([FromQuery] Guid? tenantId, [FromQuery] string? status, CancellationToken ct) =>
        service.QueueAsync(tenantId, status, ct);

    [HttpGet("api/admin/tenant-change-requests/{requestId:guid}")]
    public Task<TenantChangeRequestView> Get(Guid requestId, CancellationToken ct) => service.GetAsync(null, requestId, ct);

    [HttpPost("api/admin/tenant-change-requests/{requestId:guid}/approve")]
    public Task<TenantChangeRequestView> Approve(Guid requestId, TenantChangeDecision input, CancellationToken ct) =>
        service.ApproveAsync(requestId, input, ct);

    [HttpPost("api/admin/tenant-change-requests/{requestId:guid}/reject")]
    public Task<TenantChangeRequestView> Reject(Guid requestId, TenantChangeDecision input, CancellationToken ct) =>
        service.RejectAsync(requestId, input, ct);

    [HttpPost("api/admin/tenant-change-requests/{requestId:guid}/request-more-info")]
    public Task<TenantChangeRequestView> MoreInfo(Guid requestId, TenantChangeDecision input, CancellationToken ct) =>
        service.RequestMoreInfoAsync(requestId, input, ct);

    [HttpGet("api/admin/tenant-change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view")]
    public async Task<IActionResult> View(Guid requestId, Guid attachmentId, CancellationToken ct) =>
        ChangeRequestFiles.Preview(this, await service.DownloadAsync(null, requestId, attachmentId, ct));

    [HttpGet("api/admin/tenants/{tenantId:guid}/profile-changes")]
    public Task<IReadOnlyList<TenantProfileChangeView>> ProfileChanges(Guid tenantId, CancellationToken ct) =>
        service.ProfileChangesAsync(tenantId, true, ct);
}

internal static class ChangeRequestFiles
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
