using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/companies/{companyId:guid}/memberships"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyMembershipsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<MembershipPage<MembershipSummary>> List(Guid companyId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => await mediator.Send(new ListCompanyMembershipsQuery(companyId, page, pageSize), ct);
    [HttpGet("{membershipId:guid}")]
    public async Task<MembershipSummary> Get(Guid companyId, Guid membershipId, CancellationToken ct) => await mediator.Send(new GetCompanyMembershipQuery(companyId, membershipId), ct);
    [HttpGet("{membershipId:guid}/history")]
    public Task<IReadOnlyList<MembershipHistoryView>> History(Guid companyId, Guid membershipId, CancellationToken ct) => mediator.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory.MembershipOwnerHistoryQuery(companyId, membershipId), ct);
    [HttpPost("{membershipId:guid}/leave")]
    public Task<MembershipView> Leave(Guid companyId, Guid membershipId, MembershipLeaveInput input, CancellationToken ct) => mediator.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership.LeaveCompanyMembershipCommand(companyId, membershipId, input), ct);
}
