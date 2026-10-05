using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantWorkspaceController(ITenantWorkspaceService workspaceService)
    : ControllerBase
{
    [HttpGet("profile")]
    [ProducesResponseType<TenantProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantProfileResponse>> GetProfile(
        Guid tenantId,
        CancellationToken cancellationToken) =>
        Ok(await workspaceService.GetProfileAsync(tenantId, cancellationToken));

    [HttpPut("profile")]
    [ProducesResponseType<TenantProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantProfileResponse>> UpdateProfile(
        Guid tenantId,
        UpdateTenantProfileRequest request,
        CancellationToken cancellationToken) =>
        Ok(await workspaceService.UpdateProfileAsync(tenantId, request, cancellationToken));

    [HttpGet("branding")]
    [ProducesResponseType<TenantBrandingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantBrandingResponse>> GetBranding(
        Guid tenantId,
        CancellationToken cancellationToken) =>
        Ok(await workspaceService.GetBrandingAsync(tenantId, cancellationToken));

    [HttpPut("branding")]
    [ProducesResponseType<TenantBrandingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantBrandingResponse>> UpdateBranding(
        Guid tenantId,
        UpdateTenantBrandingRequest request,
        CancellationToken cancellationToken) =>
        Ok(await workspaceService.UpdateBrandingAsync(tenantId, request, cancellationToken));

    [HttpGet("settings")]
    [ProducesResponseType<IReadOnlyList<TenantSettingResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IReadOnlyList<TenantSettingResponse>>> GetSettings(
        Guid tenantId,
        CancellationToken cancellationToken) =>
        Ok(await workspaceService.GetSettingsAsync(tenantId, cancellationToken));

    [HttpPut("settings/{key}")]
    [ProducesResponseType<TenantSettingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TenantSettingResponse>> UpsertSetting(
        Guid tenantId,
        string key,
        UpsertTenantSettingRequest request,
        CancellationToken cancellationToken) =>
        Ok(await workspaceService.UpsertSettingAsync(
            tenantId,
            key,
            request,
            cancellationToken));
}
