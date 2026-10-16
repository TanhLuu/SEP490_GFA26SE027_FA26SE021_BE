using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantOperationsController(IMediator mediator)
    : ControllerBase
{
    [HttpPost("suspend")]
    public Task<TenantLifecycleResponse> Suspend(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) =>
        mediator.Send(new CQRS.AdminTenantOperations.Commands.ChangeSuspension.ChangeSuspensionCommand(tenantId, true, request), ct);

    [HttpPost("restore")]
    public Task<TenantLifecycleResponse> Restore(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) =>
        mediator.Send(new CQRS.AdminTenantOperations.Commands.ChangeSuspension.ChangeSuspensionCommand(tenantId, false, request), ct);

    [HttpPost("reactivate")]
    public async Task<ActionResult<TenantLifecycleResponse>> Reactivate(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Commands.Reactivate.ReactivateCommand(tenantId), cancellationToken));

    [HttpPost("start-closing")]
    public async Task<ActionResult<TenantLifecycleResponse>> StartClosing(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Commands.StartClosing.StartClosingCommand(tenantId), cancellationToken));

    [HttpPost("close")]
    public async Task<ActionResult<TenantLifecycleResponse>> Close(Guid tenantId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminTenantOperations.Commands.Close.CloseCommand(tenantId), cancellationToken));
}
