using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/admin/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantOperationsController(MediatR.IMediator service) : ControllerBase
{
    [HttpPost("suspend")]
    public Task<TenantLifecycleResponse> Suspend(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsChangeSuspension.TenantOperationsChangeSuspensionCommand(tenantId, true, request), ct);
    [HttpPost("restore")]
    public Task<TenantLifecycleResponse> Restore(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsChangeSuspension.TenantOperationsChangeSuspensionCommand(tenantId, false, request), ct);
    [HttpPost("reactivate")]
    public async Task<ActionResult<TenantLifecycleResponse>> Reactivate(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsReactivate.TenantOperationsReactivateCommand(tenantId), cancellationToken));
    [HttpPost("start-closing")]
    public async Task<ActionResult<TenantLifecycleResponse>> StartClosing(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsStartClosing.TenantOperationsStartClosingCommand(tenantId), cancellationToken));
    [HttpPost("close")]
    public async Task<ActionResult<TenantLifecycleResponse>> Close(Guid tenantId, CancellationToken cancellationToken) => Ok(await service.Send(new BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsClose.TenantOperationsCloseCommand(tenantId), cancellationToken));
}
