using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/companies/{companyId:guid}/memberships"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyMembershipsController(IMediator mediator, MediatR.ISender names, MediatR.ISender lifecycle) : ControllerBase
{
    [HttpGet]
    public async Task<MembershipPage<MembershipSummary>> List(Guid companyId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => await names.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMembers.DisplayMembersQuery(await mediator.Send(new ListCompanyMembershipsQuery(companyId, page, pageSize), ct)), ct);
    [HttpGet("{membershipId:guid}")]
    public async Task<MembershipSummary> Get(Guid companyId, Guid membershipId, CancellationToken ct) => await names.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMember.DisplayMemberQuery(await mediator.Send(new GetCompanyMembershipQuery(companyId, membershipId), ct)), ct);
    [HttpGet("{membershipId:guid}/history")]
    public Task<IReadOnlyList<MembershipHistory>> History(Guid companyId, Guid membershipId, CancellationToken ct) => lifecycle.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory.MembershipOwnerHistoryQuery(companyId, membershipId), ct);
    [HttpPost("{membershipId:guid}/leave")]
    public Task<Membership> Leave(Guid companyId, Guid membershipId, MembershipLeaveInput input, [FromServices] MediatR.ISender leave, CancellationToken ct) => leave.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership.LeaveCompanyMembershipCommand(companyId, membershipId, input), ct);
}
