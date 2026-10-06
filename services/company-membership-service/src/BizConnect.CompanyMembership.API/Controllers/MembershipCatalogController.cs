using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.RemoveTierBenefit;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SaveRequirement;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SaveTier;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SaveTierBenefit;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetRequirementActive;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetTierActive;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetRequirement;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetTier;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListRequirements;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListTierBenefits;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListTiers;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-tiers"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipTiersController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipTier>> List(Guid tenantId, CancellationToken ct, [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => mediator.Send(new ListTiersQuery(tenantId, status, page, pageSize), ct);
    [HttpGet("{tierId:guid}")] public Task<MembershipTier> Get(Guid tenantId, Guid tierId, CancellationToken ct) => mediator.Send(new GetTierQuery(tenantId, tierId), ct);
    [HttpPost] public async Task<ActionResult<MembershipTier>> Create(Guid tenantId, TierInput input, CancellationToken ct)
    { var tier = await mediator.Send(new SaveTierCommand(tenantId, null, input), ct); return CreatedAtAction(nameof(Get), new { tenantId, tierId = tier.TierId }, tier); }
    [HttpPut("{tierId:guid}")] public Task<MembershipTier> Update(Guid tenantId, Guid tierId, TierInput input, CancellationToken ct) => mediator.Send(new SaveTierCommand(tenantId, tierId, input), ct);
    [HttpPost("{tierId:guid}/activate")] public Task<MembershipTier> Activate(Guid tenantId, Guid tierId, CancellationToken ct) => mediator.Send(new SetTierActiveCommand(tenantId, tierId, true), ct);
    [HttpPost("{tierId:guid}/deactivate")] public Task<MembershipTier> Deactivate(Guid tenantId, Guid tierId, CancellationToken ct) => mediator.Send(new SetTierActiveCommand(tenantId, tierId, false), ct);
    [HttpGet("{tierId:guid}/benefits")] public Task<IReadOnlyList<MembershipTierBenefit>> Benefits(Guid tenantId, Guid tierId, CancellationToken ct) => mediator.Send(new ListTierBenefitsQuery(tenantId, tierId), ct);
    [HttpPost("{tierId:guid}/benefits")] public async Task<ActionResult<MembershipTierBenefit>> AddBenefit(Guid tenantId, Guid tierId, BenefitInput input, CancellationToken ct)
    { var benefit = await mediator.Send(new SaveTierBenefitCommand(tenantId, tierId, null, input), ct); return CreatedAtAction(nameof(Benefits), new { tenantId, tierId }, benefit); }
    [HttpPut("{tierId:guid}/benefits/{benefitId:guid}")] public Task<MembershipTierBenefit> UpdateBenefit(Guid tenantId, Guid tierId, Guid benefitId, BenefitInput input, CancellationToken ct) => mediator.Send(new SaveTierBenefitCommand(tenantId, tierId, benefitId, input), ct);
    [HttpDelete("{tierId:guid}/benefits/{benefitId:guid}")] public async Task<IActionResult> RemoveBenefit(Guid tenantId, Guid tierId, Guid benefitId, CancellationToken ct)
    { await mediator.Send(new RemoveTierBenefitCommand(tenantId, tierId, benefitId), ct); return NoContent(); }
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-requirements"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipRequirementsController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipRequirement>> List(Guid tenantId, CancellationToken ct, [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => mediator.Send(new ListRequirementsQuery(tenantId, status, page, pageSize), ct);
    [HttpGet("{requirementId:guid}")] public Task<MembershipRequirement> Get(Guid tenantId, Guid requirementId, CancellationToken ct) => mediator.Send(new GetRequirementQuery(tenantId, requirementId), ct);
    [HttpPost] public async Task<ActionResult<MembershipRequirement>> Create(Guid tenantId, RequirementInput input, CancellationToken ct)
    { var requirement = await mediator.Send(new SaveRequirementCommand(tenantId, null, input), ct); return CreatedAtAction(nameof(Get), new { tenantId, requirementId = requirement.MembershipRequirementId }, requirement); }
    [HttpPut("{requirementId:guid}")] public Task<MembershipRequirement> Update(Guid tenantId, Guid requirementId, RequirementInput input, CancellationToken ct) => mediator.Send(new SaveRequirementCommand(tenantId, requirementId, input), ct);
    [HttpPost("{requirementId:guid}/activate")] public Task<MembershipRequirement> Activate(Guid tenantId, Guid requirementId, VersionCommand input, CancellationToken ct) => mediator.Send(new SetRequirementActiveCommand(tenantId, requirementId, input, true), ct);
    [HttpPost("{requirementId:guid}/deactivate")] public Task<MembershipRequirement> Deactivate(Guid tenantId, Guid requirementId, VersionCommand input, CancellationToken ct) => mediator.Send(new SetRequirementActiveCommand(tenantId, requirementId, input, false), ct);
}
