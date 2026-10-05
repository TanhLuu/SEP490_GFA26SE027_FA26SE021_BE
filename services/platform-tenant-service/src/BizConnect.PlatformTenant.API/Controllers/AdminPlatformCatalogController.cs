using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/platform")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminPlatformCatalogController(IPlatformCatalogService catalogService)
    : ControllerBase
{
    [HttpGet("plans")]
    [ProducesResponseType<IReadOnlyList<PlatformPlanResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformPlanResponse>>> GetPlans(
        [FromQuery] CatalogStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await catalogService.GetPlansAsync(status, cancellationToken));

    [HttpPost("plans")]
    [ProducesResponseType<PlatformPlanResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformPlanResponse>> CreatePlan(
        CreatePlatformPlanRequest request,
        CancellationToken cancellationToken)
    {
        var response = await catalogService.CreatePlanAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPut("plans/{planId:guid}")]
    [ProducesResponseType<PlatformPlanResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformPlanResponse>> UpdatePlan(
        Guid planId,
        UpdatePlatformPlanRequest request,
        CancellationToken cancellationToken) =>
        Ok(await catalogService.UpdatePlanAsync(planId, request, cancellationToken));

    [HttpPost("plans/{planId:guid}/versions")]
    [ProducesResponseType<PlanVersionResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlanVersionResponse>> CreatePlanVersion(
        Guid planId,
        CreatePlanVersionRequest request,
        CancellationToken cancellationToken)
    {
        var response = await catalogService.CreatePlanVersionAsync(
            planId,
            request,
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpGet("features")]
    [ProducesResponseType<IReadOnlyList<FeatureDefinitionResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FeatureDefinitionResponse>>> GetFeatures(
        [FromQuery] CatalogStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await catalogService.GetFeaturesAsync(status, cancellationToken));

    [HttpPost("features")]
    [ProducesResponseType<FeatureDefinitionResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<FeatureDefinitionResponse>> CreateFeature(
        CreateFeatureDefinitionRequest request,
        CancellationToken cancellationToken)
    {
        var response = await catalogService.CreateFeatureAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPut("features/{featureId:guid}")]
    [ProducesResponseType<FeatureDefinitionResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FeatureDefinitionResponse>> UpdateFeature(
        Guid featureId,
        UpdateFeatureDefinitionRequest request,
        CancellationToken cancellationToken) =>
        Ok(await catalogService.UpdateFeatureAsync(featureId, request, cancellationToken));

    [HttpGet("quotas")]
    [ProducesResponseType<IReadOnlyList<QuotaDefinitionResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<QuotaDefinitionResponse>>> GetQuotas(
        CancellationToken cancellationToken) =>
        Ok(await catalogService.GetQuotasAsync(cancellationToken));

    [HttpPost("quotas")]
    [ProducesResponseType<QuotaDefinitionResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<QuotaDefinitionResponse>> CreateQuota(
        CreateQuotaDefinitionRequest request,
        CancellationToken cancellationToken)
    {
        var response = await catalogService.CreateQuotaAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPut("quotas/{quotaId:guid}")]
    [ProducesResponseType<QuotaDefinitionResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<QuotaDefinitionResponse>> UpdateQuota(
        Guid quotaId,
        UpdateQuotaDefinitionRequest request,
        CancellationToken cancellationToken) =>
        Ok(await catalogService.UpdateQuotaAsync(quotaId, request, cancellationToken));
}
