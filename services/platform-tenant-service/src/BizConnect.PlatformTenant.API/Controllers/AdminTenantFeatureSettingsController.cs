using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.SetTenantFeatureSetting;
using BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Queries.GetTenantFeatureSettings;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/tenants/{tenantId:guid}/feature-settings")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
public sealed class AdminTenantFeatureSettingsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<EffectiveEntitlementsResponse> Get(Guid tenantId, CancellationToken ct) =>
        mediator.Send(new GetTenantFeatureSettingsQuery(tenantId), ct);

    [HttpPut("{featureCode}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<EffectiveFeatureResponse> Set(Guid tenantId, string featureCode, UpdateTenantFeaturePreferenceRequest request, CancellationToken ct) =>
        mediator.Send(new SetTenantFeatureSettingCommand(tenantId, featureCode, request), ct);
}
