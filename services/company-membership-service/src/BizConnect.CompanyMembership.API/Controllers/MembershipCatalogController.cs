using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-tiers"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipTiersController(MembershipCatalogService service) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipTier>> List(Guid tenantId, CancellationToken ct, [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => service.TiersAsync(tenantId, status, page, pageSize, ct);
    [HttpGet("{tierId:guid}")] public Task<MembershipTier> Get(Guid tenantId, Guid tierId, CancellationToken ct) => service.GetTierAsync(tenantId, tierId, ct);
    [HttpPost] public async Task<ActionResult<MembershipTier>> Create(Guid tenantId, TierInput input, CancellationToken ct)
    { var tier = await service.WriteTierAsync(tenantId, null, input, ct); return CreatedAtAction(nameof(Get), new { tenantId, tierId = tier.TierId }, tier); }
    [HttpPut("{tierId:guid}")] public Task<MembershipTier> Update(Guid tenantId, Guid tierId, TierInput input, CancellationToken ct) => service.WriteTierAsync(tenantId, tierId, input, ct);
    [HttpPost("{tierId:guid}/activate")] public Task<MembershipTier> Activate(Guid tenantId, Guid tierId, CancellationToken ct) => service.SetTierActiveAsync(tenantId, tierId, true, ct);
    [HttpPost("{tierId:guid}/deactivate")] public Task<MembershipTier> Deactivate(Guid tenantId, Guid tierId, CancellationToken ct) => service.SetTierActiveAsync(tenantId, tierId, false, ct);
    [HttpGet("{tierId:guid}/benefits")] public Task<IReadOnlyList<MembershipTierBenefit>> Benefits(Guid tenantId, Guid tierId, CancellationToken ct) => service.BenefitsAsync(tenantId, tierId, ct);
    [HttpPost("{tierId:guid}/benefits")] public async Task<ActionResult<MembershipTierBenefit>> AddBenefit(Guid tenantId, Guid tierId, BenefitInput input, CancellationToken ct)
    { var benefit = await service.WriteBenefitAsync(tenantId, tierId, null, input, ct); return CreatedAtAction(nameof(Benefits), new { tenantId, tierId }, benefit); }
    [HttpPut("{tierId:guid}/benefits/{benefitId:guid}")] public Task<MembershipTierBenefit> UpdateBenefit(Guid tenantId, Guid tierId, Guid benefitId, BenefitInput input, CancellationToken ct) => service.WriteBenefitAsync(tenantId, tierId, benefitId, input, ct);
    [HttpDelete("{tierId:guid}/benefits/{benefitId:guid}")] public async Task<IActionResult> RemoveBenefit(Guid tenantId, Guid tierId, Guid benefitId, CancellationToken ct)
    { await service.RemoveBenefitAsync(tenantId, tierId, benefitId, ct); return NoContent(); }
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-requirements"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipRequirementsController(MembershipCatalogService service) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipRequirement>> List(Guid tenantId, CancellationToken ct, [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => service.RequirementsAsync(tenantId, status, page, pageSize, ct);
    [HttpGet("{requirementId:guid}")] public Task<MembershipRequirement> Get(Guid tenantId, Guid requirementId, CancellationToken ct) => service.GetRequirementAsync(tenantId, requirementId, ct);
    [HttpPost] public async Task<ActionResult<MembershipRequirement>> Create(Guid tenantId, RequirementInput input, CancellationToken ct)
    { var requirement = await service.WriteRequirementAsync(tenantId, null, input, ct); return CreatedAtAction(nameof(Get), new { tenantId, requirementId = requirement.MembershipRequirementId }, requirement); }
    [HttpPut("{requirementId:guid}")] public Task<MembershipRequirement> Update(Guid tenantId, Guid requirementId, RequirementInput input, CancellationToken ct) => service.WriteRequirementAsync(tenantId, requirementId, input, ct);
    [HttpPost("{requirementId:guid}/activate")] public Task<MembershipRequirement> Activate(Guid tenantId, Guid requirementId, VersionCommand input, CancellationToken ct) => service.SetRequirementActiveAsync(tenantId, requirementId, input, true, ct);
    [HttpPost("{requirementId:guid}/deactivate")] public Task<MembershipRequirement> Deactivate(Guid tenantId, Guid requirementId, VersionCommand input, CancellationToken ct) => service.SetRequirementActiveAsync(tenantId, requirementId, input, false, ct);
}
