using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-invitations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationMembershipInvitationsController(MembershipInvitationService service) : ControllerBase
{
    [HttpPost] public async Task<ActionResult<MembershipInvitationView>> Create(Guid tenantId, InvitationCreateInput input, CancellationToken ct)
    { var view = await service.CreateAsync(tenantId, input, ct); return CreatedAtAction(nameof(Get), new { tenantId, invitationId = view.Invitation.InvitationId }, view); }
    [HttpGet] public Task<MembershipPage<MembershipInvitationView>> List(Guid tenantId, CancellationToken ct,
        [FromQuery] MembershipInvitationStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        service.AssociationListAsync(tenantId, status, page, pageSize, ct);
    [HttpGet("{invitationId:guid}")] public Task<MembershipInvitationView> Get(Guid tenantId, Guid invitationId, CancellationToken ct) =>
        service.AssociationGetAsync(tenantId, invitationId, ct);
    [HttpPost("{invitationId:guid}/cancel")] public Task<MembershipInvitationView> Cancel(Guid tenantId, Guid invitationId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] InvitationCommand? input, CancellationToken ct) =>
        service.CancelAsync(tenantId, invitationId, ct);
}

[ApiController, Authorize, Route("api/companies/{companyId:guid}/membership-invitations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BusinessMembershipInvitationsController(MembershipInvitationService service) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipInvitationView>> List(Guid companyId, CancellationToken ct,
        [FromQuery] MembershipInvitationStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        service.BusinessListAsync(companyId, status, page, pageSize, ct);
    [HttpGet("{invitationId:guid}")] public Task<MembershipInvitationView> Get(Guid companyId, Guid invitationId, CancellationToken ct) =>
        service.BusinessGetAsync(companyId, invitationId, ct);
    [HttpPost("{invitationId:guid}/accept")] public Task<InvitationAcceptanceView> Accept(Guid companyId, Guid invitationId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] InvitationCommand? input, CancellationToken ct) =>
        service.AcceptAsync(companyId, invitationId, ct);
    [HttpPost("{invitationId:guid}/decline")] public Task<MembershipInvitationView> Decline(Guid companyId, Guid invitationId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] InvitationCommand? input, CancellationToken ct) =>
        service.DeclineAsync(companyId, invitationId, ct);
}
