using BizConnect.CompanyMembership.API.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Features.Community;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.CommunityParticipantNames;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityEligibility;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityMembership;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.ValidateCommunityTargets;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Route("api/internal/community/tenants/{tenantId:guid}"), RequestSizeLimit(32768)]
[Authorize(AuthenticationSchemes = CommunityLookupAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CommunityLookupController(IMediator mediator) : ControllerBase
{
    private bool Bound(Guid tenant) => tenant != Guid.Empty && User.FindFirst("tenant_id")?.Value == tenant.ToString("D");
    [HttpPost("targets/validate")]
    public async Task<ActionResult<TargetValidationResult>> Targets(Guid tenantId, IReadOnlyList<TypedTarget> targets, CancellationToken ct)
    {
        if (!Bound(tenantId))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new ValidateCommunityTargetsQuery(tenantId, targets), ct));
    }

    [HttpGet("companies/{companyId:guid}/membership-context")]
    public async Task<ActionResult<MembershipContext>> Context(Guid tenantId, Guid companyId, CancellationToken ct)
    {
        if (!Bound(tenantId))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetCommunityMembershipQuery(tenantId, companyId), ct));
    }

    [HttpPost("voting-eligibility")]
    public async Task<ActionResult<EligibilityResult>> Eligibility(Guid tenantId, EligibilityInput input, CancellationToken ct)
    {
        if (!Bound(tenantId))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetCommunityEligibilityQuery(tenantId, input), ct));
    }

    [HttpPost("participant-names")]
    public async Task<ActionResult<IReadOnlyList<ParticipantName>>> ParticipantNames(Guid tenantId, ParticipantDirectoryRequest request, CancellationToken ct)
    {
        if (!Bound(tenantId))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new CommunityParticipantNamesQuery(tenantId, request), ct));
    }

    // Notification fan-out: Business Owner accounts of ACTIVE member companies, 100 companies per page.
    [HttpGet("member-owner-accounts")]
    public async Task<ActionResult<MemberOwnerAccounts>> MemberOwners(Guid tenantId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] Guid[]? packageIds = null,
        [FromQuery] int? expiringWithinDays = null)
    {
        if (!Bound(tenantId))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetMemberOwnerAccountsQuery(tenantId, page, packageIds, expiringWithinDays), ct));
    }
}
