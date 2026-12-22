using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ListAssociationLegalQueue;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAdminAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAdminAssociationLegalDocument;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.ApproveAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RejectAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RequestAssociationLegalInformation;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CancelAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SuspendOverdueAssociationLegal;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.OpenAssociationReverification;

using BizConnect.PlatformTenant.API.Authentication;

using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.Documents;
namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>The platform's review of association legal dossiers (Super Admin).</summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminAssociationVerificationsController(IMediator mediator) : ControllerBase
{
    [HttpGet("api/admin/association-verifications")]
    public Task<PagedResponse<AssociationVerificationQueueItem>> Queue(
        [FromQuery] string? status, [FromQuery] DateTimeOffset? dueBy, CancellationToken ct,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] bool reviewOverdue = false) =>
        mediator.Send(new ListAssociationLegalQueueQuery(status, page, pageSize, dueBy, reviewOverdue), ct);
    [HttpGet("api/admin/tenants/{tenantId:guid}/legal-verification")]
    public async Task<AssociationLegalView> Get(Guid tenantId, CancellationToken ct) => await mediator.Send(new GetAdminAssociationLegalQuery(tenantId), ct);
    [ProtectedDocumentPages]
    [HttpGet("api/admin/tenants/{tenantId:guid}/legal-verification/documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid tenantId, Guid documentId, CancellationToken ct) => LegalFiles.Preview(this, await mediator.Send(new ReadAdminAssociationLegalDocumentQuery(tenantId, documentId), ct));
    [HttpPost("api/admin/tenants/{tenantId:guid}/legal-verification/reverification")]
    public async Task<AssociationLegalView> Reverify(Guid tenantId, AssociationReverificationRequest input, CancellationToken ct) => await mediator.Send(new OpenAssociationReverificationCommand(tenantId, input), ct);
    [HttpPost("api/admin/association-verifications/{verificationId:guid}/approve")]
    public async Task<AssociationLegalView> Approve(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => await mediator.Send(new ApproveAssociationLegalCommand(verificationId, input), ct);
    [HttpPost("api/admin/association-verifications/{verificationId:guid}/reject")]
    public async Task<AssociationLegalView> Reject(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => await mediator.Send(new RejectAssociationLegalCommand(verificationId, input), ct);
    [HttpPost("api/admin/association-verifications/{verificationId:guid}/request-more-info")]
    public async Task<AssociationLegalView> MoreInfo(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => await mediator.Send(new RequestAssociationLegalInformationCommand(verificationId, input), ct);
    [HttpPost("api/admin/association-verifications/{verificationId:guid}/cancel")]
    public async Task<AssociationLegalView> Cancel(Guid verificationId, AssociationVerificationDecision input, CancellationToken ct) => await mediator.Send(new CancelAssociationLegalCommand(verificationId, input), ct);
    [HttpPost("api/admin/association-verifications/{verificationId:guid}/suspend")]
    public async Task<AssociationLegalView> Suspend(Guid verificationId, AssociationVerificationVersion input, CancellationToken ct) => await mediator.Send(new SuspendOverdueAssociationLegalCommand(verificationId, input), ct);
}
