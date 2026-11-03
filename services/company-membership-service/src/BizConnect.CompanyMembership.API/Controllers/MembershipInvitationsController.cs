using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CancelInvitation;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DeclineInvitation;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListTenantInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-invitations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationMembershipInvitationsController(IMediator mediator, MediatR.ISender names) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<MembershipInvitationView>> Create(Guid tenantId, InvitationCreateInput input, CancellationToken ct)
    {
        var view = await mediator.Send(new CreateInvitationCommand(tenantId, input), ct);
        return StatusCode(201, view);
    }

    [HttpGet]
    public async Task<MembershipPage<MembershipInvitationView>> List(Guid tenantId, CancellationToken ct, [FromQuery] MembershipInvitationStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => await names.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayInvitations.DisplayInvitationsQuery(await mediator.Send(new ListTenantInvitationsQuery(tenantId, status, page, pageSize), ct)), ct);
    [HttpPost("{invitationId:guid}/cancel")]
    public Task<MembershipInvitationView> Cancel(Guid tenantId, Guid invitationId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] InvitationCommand? input, CancellationToken ct) => mediator.Send(new CancelInvitationCommand(tenantId, invitationId), ct);
}

[ApiController, Authorize, Route("api/companies/{companyId:guid}/membership-invitations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BusinessMembershipInvitationsController(IMediator mediator, MediatR.ISender names) : ControllerBase
{
    [HttpGet]
    public async Task<MembershipPage<MembershipInvitationView>> List(Guid companyId, CancellationToken ct, [FromQuery] MembershipInvitationStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => await names.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayInvitations.DisplayInvitationsQuery(await mediator.Send(new ListCompanyInvitationsQuery(companyId, status, page, pageSize), ct)), ct);
    [HttpPost("{invitationId:guid}/accept")]
    public Task<InvitationAcceptanceView> Accept(Guid companyId, Guid invitationId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] InvitationCommand? input, CancellationToken ct) => mediator.Send(new AcceptInvitationCommand(companyId, invitationId), ct);
    [HttpPost("{invitationId:guid}/decline")]
    public Task<MembershipInvitationView> Decline(Guid companyId, Guid invitationId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] InvitationCommand? input, CancellationToken ct) => mediator.Send(new DeclineInvitationCommand(companyId, invitationId), ct);
}

// Association administrator lookup of invitable (ACTIVE) companies for the tenant: search required, public display identity only.
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/company-lookup")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationCompanyLookupController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<MembershipPage<CompanyLookupItem>> Lookup(Guid tenantId, CancellationToken ct, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 10) => mediator.Send(new LookupCompaniesQuery(tenantId, search, page, pageSize), ct);
}
