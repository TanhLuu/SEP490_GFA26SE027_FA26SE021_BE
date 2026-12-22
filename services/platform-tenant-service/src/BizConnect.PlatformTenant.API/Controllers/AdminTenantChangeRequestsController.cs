

using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;

using BizConnect.PlatformTenant.API.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.Documents;
namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>The platform's review of association change requests (Super Admin).</summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantChangeRequestsController(MediatR.IMediator service) : ControllerBase
{
    [HttpGet("api/admin/tenant-change-requests")]
    public Task<IReadOnlyList<TenantChangeRequestView>> Queue([FromQuery] Guid? tenantId, [FromQuery] string? status, CancellationToken ct, [FromQuery] bool reviewOverdue = false) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequestQueue.GetTenantChangeRequestQueueQuery(tenantId, status, reviewOverdue), ct);
    [HttpGet("api/admin/tenant-change-requests/{requestId:guid}")]
    public Task<TenantChangeRequestView> Get(Guid requestId, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequest.GetTenantChangeRequestQuery(null, requestId), ct);
    [HttpPost("api/admin/tenant-change-requests/{requestId:guid}/approve")]
    public Task<TenantChangeRequestView> Approve(Guid requestId, TenantChangeDecision input, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.ApproveTenantChangeRequest.ApproveTenantChangeRequestCommand(requestId, input), ct);
    [HttpPost("api/admin/tenant-change-requests/{requestId:guid}/reject")]
    public Task<TenantChangeRequestView> Reject(Guid requestId, TenantChangeDecision input, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RejectTenantChangeRequest.RejectTenantChangeRequestCommand(requestId, input), ct);
    [HttpPost("api/admin/tenant-change-requests/{requestId:guid}/request-more-info")]
    public Task<TenantChangeRequestView> MoreInfo(Guid requestId, TenantChangeDecision input, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RequestTenantChangeInformation.RequestTenantChangeInformationCommand(requestId, input), ct);
    [ProtectedDocumentPages]
    [HttpGet("api/admin/tenant-change-requests/{requestId:guid}/attachments/{attachmentId:guid}/view")]
    public async Task<IActionResult> View(Guid requestId, Guid attachmentId, CancellationToken ct) => ChangeRequestFiles.Preview(this, await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.DownloadTenantChangeAttachment.DownloadTenantChangeAttachmentQuery(null, requestId, attachmentId), ct));
    [HttpGet("api/admin/tenants/{tenantId:guid}/profile-changes")]
    public Task<IReadOnlyList<TenantProfileChangeView>> ProfileChanges(Guid tenantId, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantProfileChanges.GetTenantProfileChangesQuery(tenantId, true), ct);
}
