

using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.API.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
/// <summary>The association asks the platform to change its verified identity and contact values.</summary>
[ApiController]
[Route("api/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantChangeRequestsController(MediatR.IMediator service) : ControllerBase
{
    [HttpGet("change-requests")]
    public Task<IReadOnlyList<TenantChangeRequestView>> List(Guid tenantId, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequests.GetTenantChangeRequestsQuery(tenantId), ct);
    [HttpGet("change-requests/{requestId:guid}")]
    public Task<TenantChangeRequestView> Get(Guid tenantId, Guid requestId, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequest.GetTenantChangeRequestQuery(tenantId, requestId), ct);
    [HttpPost("change-requests"), RequestSizeLimit(65536)]
    public async Task<ActionResult<TenantChangeRequestView>> Create(Guid tenantId, TenantChangeRequestInput input, CancellationToken ct) => StatusCode(StatusCodes.Status201Created, await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.CreateTenantChangeRequest.CreateTenantChangeRequestCommand(tenantId, input), ct));
    [HttpPut("change-requests/{requestId:guid}"), RequestSizeLimit(65536)]
    public Task<TenantChangeRequestView> Update(Guid tenantId, Guid requestId, TenantChangeRequestUpdate input, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.UpdateTenantChangeRequest.UpdateTenantChangeRequestCommand(tenantId, requestId, input), ct);
    [HttpPost("change-requests/{requestId:guid}/submit")]
    public Task<TenantChangeRequestView> Submit(Guid tenantId, Guid requestId, TenantChangeVersion input, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.SubmitTenantChangeRequest.SubmitTenantChangeRequestCommand(tenantId, requestId, input), ct);
    [HttpPost("change-requests/{requestId:guid}/recall")]
    public Task<TenantChangeRequestView> Recall(Guid tenantId, Guid requestId, TenantChangeVersion input, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RecallTenantChangeRequest.RecallTenantChangeRequestCommand(tenantId, requestId, input), ct);
    [HttpPost("change-requests/{requestId:guid}/cancel")]
    public Task<TenantChangeRequestView> Cancel(Guid tenantId, Guid requestId, TenantChangeVersion input, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.CancelTenantChangeRequest.CancelTenantChangeRequestCommand(tenantId, requestId, input), ct);
    [HttpPost("change-requests/{requestId:guid}/attachments"), RequestSizeLimit(5_400_000)]
    public async Task<TenantChangeAttachmentInfo> Upload(Guid tenantId, Guid requestId, [FromForm] long version, IFormFile file, CancellationToken ct, [FromForm] string? documentType = null)
    {
        if (file.Length > TenantChangeRequestRules.MaximumAttachmentBytes)
            throw new ApplicationValidationException("Attachment must be at most 5 MB.", "ATTACHMENT_INVALID");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.UploadTenantChangeAttachment.UploadTenantChangeAttachmentCommand(tenantId, requestId, version, file.FileName, file.ContentType, stream.ToArray(), documentType), ct);
    }

    [HttpDelete("change-requests/{requestId:guid}/attachments/{attachmentId:guid}")]
    public async Task<IActionResult> DeleteAttachment(Guid tenantId, Guid requestId, Guid attachmentId, [FromBody] TenantChangeVersion input, CancellationToken ct)
    {
        await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.DeleteTenantChangeAttachment.DeleteTenantChangeAttachmentCommand(tenantId, requestId, attachmentId, input.Version), ct);
        return NoContent();
    }

    [HttpGet("change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view")]
    public async Task<IActionResult> View(Guid tenantId, Guid requestId, Guid attachmentId, CancellationToken ct) => ChangeRequestFiles.Preview(this, await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.DownloadTenantChangeAttachment.DownloadTenantChangeAttachmentQuery(tenantId, requestId, attachmentId), ct));
    [HttpGet("profile-changes")]
    public Task<IReadOnlyList<TenantProfileChangeView>> ProfileChanges(Guid tenantId, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantProfileChanges.GetTenantProfileChangesQuery(tenantId, false), ct);
    [HttpGet("change-requests/document-types")]
    public Task<IReadOnlyList<AssociationDocumentType>> DocumentTypes(Guid tenantId, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeDocumentTypes.GetTenantChangeDocumentTypesQuery(tenantId), ct);
}
