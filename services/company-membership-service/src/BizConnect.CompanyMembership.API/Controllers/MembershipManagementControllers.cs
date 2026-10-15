using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.ChangeRequests.Commands.CancelChangeRequest;
using BizConnect.CompanyMembership.Application.Features.ChangeRequests.Commands.CreateChangeRequest;
using BizConnect.CompanyMembership.Application.Features.ChangeRequests.Commands.ReviewChangeRequest;
using BizConnect.CompanyMembership.Application.Features.ChangeRequests.Queries.GetChangeRequest;
using BizConnect.CompanyMembership.Application.Features.ChangeRequests.Queries.ListCompanyChangeRequests;
using BizConnect.CompanyMembership.Application.Features.ChangeRequests.Queries.ListTenantChangeRequests;
using BizConnect.CompanyMembership.Application.Features.MembershipContacts.Commands.DeleteMembershipContact;
using BizConnect.CompanyMembership.Application.Features.MembershipContacts.Commands.SaveMembershipContact;
using BizConnect.CompanyMembership.Application.Features.MembershipContacts.Queries.GetMembershipContact;
using BizConnect.CompanyMembership.Application.Features.MembershipContacts.Queries.ListMembershipContacts;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyContacts;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/companies/{companyId:guid}/memberships"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyMembershipsController(IMediator mediator, MembershipDisplayReader names) : ControllerBase
{
    [HttpGet] public async Task<MembershipPage<MembershipSummary>> List(Guid companyId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => await names.MembersAsync(await mediator.Send(new ListCompanyMembershipsQuery(companyId, page, pageSize), ct), ct);
    [HttpGet("{membershipId:guid}")] public async Task<MembershipSummary> Get(Guid companyId, Guid membershipId, CancellationToken ct) => await names.MemberAsync(await mediator.Send(new GetCompanyMembershipQuery(companyId, membershipId), ct), ct);
    [HttpGet("{membershipId:guid}/contacts")] public Task<IReadOnlyList<MembershipContact>> Contacts(Guid companyId, Guid membershipId, CancellationToken ct) => mediator.Send(new ListCompanyContactsQuery(companyId, membershipId), ct);
}
[ApiController, Authorize, Route("api/companies/{companyId:guid}/memberships/{membershipId:guid}/change-requests"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyMembershipChangesController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipChangeRequest>> List(Guid companyId, Guid membershipId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListCompanyChangeRequestsQuery(companyId, membershipId, page, pageSize), ct);
    [HttpGet("{requestId:guid}")] public Task<MembershipChangeRequest> Get(Guid companyId, Guid membershipId, Guid requestId, CancellationToken ct) => mediator.Send(new GetChangeRequestQuery(companyId, membershipId, requestId, true), ct);
    [HttpPost] public async Task<ActionResult<MembershipChangeRequest>> Create(Guid companyId, Guid membershipId, ChangeRequestInput input, CancellationToken ct)
    { var row = await mediator.Send(new CreateChangeRequestCommand(companyId, membershipId, input), ct); return CreatedAtAction(nameof(Get), new { companyId, membershipId, requestId = row.ChangeRequestId }, row); }
    [HttpPost("{requestId:guid}/cancel")] public Task<MembershipChangeRequest> Cancel(Guid companyId, Guid membershipId, Guid requestId, VersionCommand input, CancellationToken ct) => mediator.Send(new CancelChangeRequestCommand(companyId, membershipId, requestId, input), ct);
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/change-requests"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationMembershipChangesController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipChangeRequest>> List(Guid tenantId, Guid membershipId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListTenantChangeRequestsQuery(tenantId, membershipId, page, pageSize), ct);
    [HttpGet("{requestId:guid}")] public Task<MembershipChangeRequest> Get(Guid tenantId, Guid membershipId, Guid requestId, CancellationToken ct) => mediator.Send(new GetChangeRequestQuery(tenantId, membershipId, requestId, false), ct);
    [HttpPost("{requestId:guid}/approve")] public Task<MembershipChangeRequest> Approve(Guid tenantId, Guid membershipId, Guid requestId, MembershipActionInput input, CancellationToken ct) => mediator.Send(new ReviewChangeRequestCommand(tenantId, membershipId, requestId, true, input), ct);
    [HttpPost("{requestId:guid}/reject")] public Task<MembershipChangeRequest> Reject(Guid tenantId, Guid membershipId, Guid requestId, MembershipActionInput input, CancellationToken ct) => mediator.Send(new ReviewChangeRequestCommand(tenantId, membershipId, requestId, false, input), ct);
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/contacts"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipContactsController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<MembershipContact>> List(Guid tenantId, Guid membershipId, CancellationToken ct) => mediator.Send(new ListMembershipContactsQuery(tenantId, membershipId), ct);
    [HttpGet("{contactId:guid}")] public Task<MembershipContact> Get(Guid tenantId, Guid membershipId, Guid contactId, CancellationToken ct) =>
        mediator.Send(new GetMembershipContactQuery(tenantId, membershipId, contactId), ct);
    [HttpPost] public async Task<ActionResult<MembershipContact>> Create(Guid tenantId, Guid membershipId, MembershipContactInput input, CancellationToken ct)
    { var row = await mediator.Send(new SaveMembershipContactCommand(tenantId, membershipId, null, input), ct); return CreatedAtAction(nameof(Get), new { tenantId, membershipId, contactId = row.MembershipContactId }, row); }
    [HttpPut("{contactId:guid}")] public Task<MembershipContact> Update(Guid tenantId, Guid membershipId, Guid contactId, MembershipContactInput input, CancellationToken ct) => mediator.Send(new SaveMembershipContactCommand(tenantId, membershipId, contactId, input), ct);
    [HttpDelete("{contactId:guid}")] public async Task<IActionResult> Delete(Guid tenantId, Guid membershipId, Guid contactId, [FromBody] VersionCommand input, CancellationToken ct)
    { await mediator.Send(new DeleteMembershipContactCommand(tenantId, membershipId, contactId, input), ct); return NoContent(); }
}
