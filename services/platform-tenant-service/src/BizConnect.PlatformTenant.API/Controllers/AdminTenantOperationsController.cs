

using BizConnect.PlatformTenant.Application.Features.TenantOperations;

using BizConnect.PlatformTenant.API.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/admin/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantOperationsController(MediatR.IMediator service) : ControllerBase
{
    [HttpPost("suspend")]
    public Task<TenantLifecycleResponse> Suspend(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ChangeTenantSuspension.ChangeTenantSuspensionCommand(tenantId, true, request), ct);
    [HttpPost("restore")]
    public Task<TenantLifecycleResponse> Restore(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ChangeTenantSuspension.ChangeTenantSuspensionCommand(tenantId, false, request), ct);
    [HttpPost("reactivate")]
    public async Task<ActionResult<TenantLifecycleResponse>> Reactivate(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ReactivateTenant.ReactivateTenantCommand(tenantId), cancellationToken));
    [HttpPost("start-closing")]
    public async Task<ActionResult<TenantLifecycleResponse>> StartClosing(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.StartTenantClosing.StartTenantClosingCommand(tenantId), cancellationToken));
    [HttpPost("close")]
    public async Task<ActionResult<TenantLifecycleResponse>> Close(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CloseTenant.CloseTenantCommand(tenantId), cancellationToken));
}
