using BizConnect.CompanyMembership.API.Security;
using BizConnect.CompanyMembership.Application.Features.Community.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Route("api/internal/community/tenants/{tenantId:guid}"), RequestSizeLimit(32768)]
[Authorize(AuthenticationSchemes = CommunityLookupAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CommunityLookupController(IMediator mediator) : ControllerBase
{
    private bool Bound(Guid tenant) => tenant != Guid.Empty && User.FindFirst("tenant_id")?.Value == tenant.ToString("D");
    [HttpPost("targets/validate")]
    public async Task<ActionResult<TargetValidationResult>> Targets(Guid tenantId, IReadOnlyList<TypedTarget> targets, CancellationToken ct)
    { if (!Bound(tenantId)) return Forbid(CommunityLookupAuthentication.SchemeName); return Ok(await mediator.Send(new ValidateCommunityTargetsQuery(tenantId, targets), ct)); }
    [HttpGet("companies/{companyId:guid}/membership-context")]
    public async Task<ActionResult<MembershipContext>> Context(Guid tenantId, Guid companyId, CancellationToken ct)
    { if (!Bound(tenantId)) return Forbid(CommunityLookupAuthentication.SchemeName); return Ok(await mediator.Send(new GetCommunityMembershipQuery(tenantId, companyId), ct)); }
    [HttpPost("voting-eligibility")]
    public async Task<ActionResult<EligibilityResult>> Eligibility(Guid tenantId, EligibilityInput input, CancellationToken ct)
    { if (!Bound(tenantId)) return Forbid(CommunityLookupAuthentication.SchemeName); return Ok(await mediator.Send(new GetCommunityEligibilityQuery(tenantId, input), ct)); }
}
