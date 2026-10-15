using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/memberships"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipsController(IMediator mediator, MembershipDisplayReader names) : ControllerBase
{
    [HttpGet("quota-usage")] public Task<MembershipQuotaUsage> QuotaUsage(Guid tenantId, CancellationToken ct) => mediator.Send(new GetMembershipQuotaUsageQuery(tenantId), ct);
    [HttpGet] public async Task<MembershipPage<MembershipSummary>> List(Guid tenantId, CancellationToken ct, [FromQuery] MembershipStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => await names.MembersAsync(await mediator.Send(new ListTenantMembershipsQuery(tenantId, status, page, pageSize), ct), ct);
    [HttpGet("{membershipId:guid}")] public async Task<MembershipSummary> Get(Guid tenantId, Guid membershipId, CancellationToken ct) => await names.MemberAsync(await mediator.Send(new GetTenantMembershipQuery(tenantId, membershipId), ct), ct);
    [HttpGet("{membershipId:guid}/history")] public Task<IReadOnlyList<MembershipHistory>> History(Guid tenantId, Guid membershipId, CancellationToken ct) => mediator.Send(new GetMembershipHistoryQuery(tenantId, membershipId), ct);
    [HttpPost("{membershipId:guid}/suspend")] public Task<Membership> Suspend(Guid tenantId, Guid membershipId, MembershipActionInput input, CancellationToken ct) => mediator.Send(new TransitionMembershipCommand(tenantId, membershipId, MembershipStatus.SUSPENDED, input), ct);
    [HttpPost("{membershipId:guid}/expire")] public Task<Membership> Expire(Guid tenantId, Guid membershipId, MembershipActionInput input, CancellationToken ct) => mediator.Send(new TransitionMembershipCommand(tenantId, membershipId, MembershipStatus.EXPIRED, input), ct);
    [HttpPost("{membershipId:guid}/cancel")] public Task<Membership> Cancel(Guid tenantId, Guid membershipId, MembershipActionInput input, CancellationToken ct) => mediator.Send(new TransitionMembershipCommand(tenantId, membershipId, MembershipStatus.CANCELLED, input), ct);
}
