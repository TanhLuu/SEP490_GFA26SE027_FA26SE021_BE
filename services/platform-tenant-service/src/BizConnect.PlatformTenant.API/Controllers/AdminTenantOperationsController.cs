using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantOperationsController(ITenantOperationsService service)
    : ControllerBase
{
    [HttpPost("suspend")]
    public Task<TenantLifecycleResponse> Suspend(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) =>
        service.ChangeSuspensionAsync(tenantId, true, request, ct);

    [HttpPost("restore")]
    public Task<TenantLifecycleResponse> Restore(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) =>
        service.ChangeSuspensionAsync(tenantId, false, request, ct);

    [HttpPost("reactivate")]
    public async Task<ActionResult<TenantLifecycleResponse>> Reactivate(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await service.ReactivateAsync(tenantId, cancellationToken));

    [HttpPost("start-closing")]
    public async Task<ActionResult<TenantLifecycleResponse>> StartClosing(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await service.StartClosingAsync(tenantId, cancellationToken));

    [HttpPost("close")]
    public async Task<ActionResult<TenantLifecycleResponse>> Close(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await service.CloseAsync(tenantId, cancellationToken));
}
