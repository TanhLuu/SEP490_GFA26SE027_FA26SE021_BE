using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}/feature-settings")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
public sealed class TenantFeatureSettingsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<EffectiveEntitlementsResponse>> Get(Guid tenantId, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.TenantFeatureSettings.Queries.Get.GetQuery(tenantId), cancellationToken));
    [HttpPut("{featureCode}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EffectiveFeatureResponse>> Set(Guid tenantId, string featureCode, UpdateTenantFeaturePreferenceRequest request, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.TenantFeatureSettings.Commands.Set.SetCommand(tenantId, featureCode, request), cancellationToken));
}
