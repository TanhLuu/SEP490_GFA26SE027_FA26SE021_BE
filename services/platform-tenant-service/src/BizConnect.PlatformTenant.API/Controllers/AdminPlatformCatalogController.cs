

using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetImplementedCatalog;

using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAdminPlanDetail;

using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.DeleteCatalogDefinition;

using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/admin/platform")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminPlatformCatalogController(IMediator mediator) : ControllerBase
{
    [HttpGet("catalog-capabilities")]
    public async Task<ActionResult<ImplementedCatalogResponse>> Capabilities(CancellationToken ct) => Ok(await mediator.Send(new GetImplementedCatalogQuery(), ct));
    [HttpGet("plans/{planId:guid}")]
    public async Task<ActionResult<PlatformPlanDetailResponse>> Plan(Guid planId, CancellationToken ct) => Ok(await mediator.Send(new GetAdminPlanDetailQuery(planId), ct));
    [HttpDelete("features/{featureId:guid}")]
    public async Task<IActionResult> DeleteFeature(Guid featureId, CancellationToken ct)
    {
        await mediator.Send(new DeleteCatalogDefinitionCommand(featureId, true), ct);
        return NoContent();
    }

    [HttpDelete("quotas/{quotaId:guid}")]
    public async Task<IActionResult> DeleteQuota(Guid quotaId, CancellationToken ct)
    {
        await mediator.Send(new DeleteCatalogDefinitionCommand(quotaId, false), ct);
        return NoContent();
    }

    [HttpGet("plans")]
    [ProducesResponseType<IReadOnlyList<PlatformPlanResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformPlanResponse>>> GetPlans([FromQuery] CatalogStatus? status, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.PlatformCatalog.Queries.GetPlans.GetPlansQuery(status), cancellationToken));
    [HttpPost("plans")]
    [ProducesResponseType<PlatformPlanResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformPlanResponse>> CreatePlan(CreatePlatformPlanRequest request, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.PlatformCatalog.Commands.CreatePlan.CreatePlanCommand(request), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPut("plans/{planId:guid}")]
    [ProducesResponseType<PlatformPlanResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformPlanResponse>> UpdatePlan(Guid planId, UpdatePlatformPlanRequest request, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.PlatformCatalog.Commands.UpdatePlan.UpdatePlanCommand(planId, request), cancellationToken));
    [HttpPost("plans/{planId:guid}/versions")]
    [ProducesResponseType<PlanVersionResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlanVersionResponse>> CreatePlanVersion(Guid planId, CreatePlanVersionRequest request, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.PlatformCatalog.Commands.CreatePlanVersion.CreatePlanVersionCommand(planId, request), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpGet("features")]
    [ProducesResponseType<IReadOnlyList<FeatureDefinitionResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FeatureDefinitionResponse>>> GetFeatures([FromQuery] CatalogStatus? status, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.PlatformCatalog.Queries.GetFeatures.GetFeaturesQuery(status), cancellationToken));
    [HttpPost("features")]
    [ProducesResponseType<FeatureDefinitionResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<FeatureDefinitionResponse>> CreateFeature(CreateFeatureDefinitionRequest request, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.PlatformCatalog.Commands.CreateFeature.CreateFeatureCommand(request), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPut("features/{featureId:guid}")]
    [ProducesResponseType<FeatureDefinitionResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FeatureDefinitionResponse>> UpdateFeature(Guid featureId, UpdateFeatureDefinitionRequest request, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.PlatformCatalog.Commands.UpdateFeature.UpdateFeatureCommand(featureId, request), cancellationToken));
    [HttpGet("quotas")]
    [ProducesResponseType<IReadOnlyList<QuotaDefinitionResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<QuotaDefinitionResponse>>> GetQuotas(CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.PlatformCatalog.Queries.GetQuotas.GetQuotasQuery(), cancellationToken));
    [HttpPost("quotas")]
    [ProducesResponseType<QuotaDefinitionResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<QuotaDefinitionResponse>> CreateQuota(CreateQuotaDefinitionRequest request, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.PlatformCatalog.Commands.CreateQuota.CreateQuotaCommand(request), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPut("quotas/{quotaId:guid}")]
    [ProducesResponseType<QuotaDefinitionResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<QuotaDefinitionResponse>> UpdateQuota(Guid quotaId, UpdateQuotaDefinitionRequest request, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.PlatformCatalog.Commands.UpdateQuota.UpdateQuotaCommand(quotaId, request), cancellationToken));
}
