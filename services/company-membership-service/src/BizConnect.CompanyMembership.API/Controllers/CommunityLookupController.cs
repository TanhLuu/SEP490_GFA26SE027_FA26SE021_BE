using BizConnect.CompanyMembership.API.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Features.Community;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.CommunityParticipantNames;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityMembership;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Route("api/internal/community/tenants/{tenantId:guid}"), RequestSizeLimit(32768)]
[Authorize(AuthenticationSchemes = CommunityLookupAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CommunityLookupController(IMediator mediator) : ControllerBase
{
    private bool Bound(Guid tenant) => tenant != Guid.Empty && User.FindFirst("tenant_id")?.Value == tenant.ToString("D");
    [HttpGet("companies/{companyId:guid}/membership-context")]
    public async Task<ActionResult<MembershipContext>> Context(Guid tenantId, Guid companyId, CancellationToken ct)
    {
        if (!Bound(tenantId))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetCommunityMembershipQuery(tenantId, companyId), ct));
    }

    [HttpGet("association-admins")]
    public async Task<ActionResult<IReadOnlyList<Guid>>> AssociationAdmins(Guid tenantId, CancellationToken ct)
    {
        if (!Bound(tenantId))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new CommunityAdminsQuery(tenantId), ct));
    }

    [HttpPost("participant-names")]
    public async Task<ActionResult<IReadOnlyList<ParticipantName>>> ParticipantNames(Guid tenantId, ParticipantDirectoryRequest request, CancellationToken ct)
    {
        if (!Bound(tenantId))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new CommunityParticipantNamesQuery(tenantId, request), ct));
    }

    // Notification fan-out: Business Owner accounts of ACTIVE member companies, 100 companies per page; callers pass the
    // previous page's nextAfter as after.
    [HttpGet("member-owner-accounts")]
    public async Task<ActionResult<MemberOwnerAccounts>> MemberOwners(Guid tenantId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] Guid[]? packageIds = null,
        [FromQuery] int? expiringWithinDays = null, [FromQuery] Guid? after = null)
    {
        if (!Bound(tenantId))
            return Forbid(CommunityLookupAuthentication.SchemeName);
        return Ok(await mediator.Send(new GetMemberOwnerAccountsQuery(tenantId, page, packageIds, expiringWithinDays, after), ct));
    }
}
