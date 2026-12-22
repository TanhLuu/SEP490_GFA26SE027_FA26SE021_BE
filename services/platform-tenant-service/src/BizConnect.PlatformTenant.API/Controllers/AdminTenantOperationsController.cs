using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ApplyUnappliedPayment;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CancelTenantSetup;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ChangeTenantSuspension;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CloseTenant;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.HoldTenantManually;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ReactivateTenant;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ResendAdministratorAccess;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.SettleUnappliedPayment;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantLifecycle;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
/// <summary>The association lifecycle: PENDING → cancelled setup; ACTIVE ⇄ SUSPENDED → CLOSED → SUSPENDED. Every change
/// carries the version the Super Admin saw and a reason.</summary>
[ApiController]
[Route("api/admin/tenants/{tenantId:guid}")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantOperationsController(IMediator mediator) : ControllerBase
{
    [HttpGet("lifecycle")]
    public Task<TenantLifecycleView> Lifecycle(Guid tenantId, CancellationToken ct) => mediator.Send(new GetTenantLifecycleQuery(tenantId), ct);
    [HttpPost("cancel-setup")]
    public Task<TenantLifecycleResponse> CancelSetup(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => mediator.Send(new CancelTenantSetupCommand(tenantId, request), ct);
    [HttpPost("suspend")]
    public Task<TenantLifecycleResponse> Suspend(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => mediator.Send(new ChangeTenantSuspensionCommand(tenantId, true, request), ct);
    [HttpPost("hold")]
    public Task<TenantLifecycleResponse> Hold(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => mediator.Send(new HoldTenantManuallyCommand(tenantId, request), ct);
    [HttpPost("restore")]
    public Task<TenantLifecycleResponse> Restore(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => mediator.Send(new ChangeTenantSuspensionCommand(tenantId, false, request), ct);
    [HttpPost("resend-access")]
    public Task<TenantLifecycleResponse> ResendAccess(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => mediator.Send(new ResendAdministratorAccessCommand(tenantId, request), ct);
    [HttpPost("close")]
    public Task<TenantLifecycleResponse> Close(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => mediator.Send(new CloseTenantCommand(tenantId, request), ct);
    [HttpPost("reactivate")]
    public Task<TenantLifecycleResponse> Reactivate(Guid tenantId, TenantSuspensionRequest request, CancellationToken ct) => mediator.Send(new ReactivateTenantCommand(tenantId, request), ct);
    [HttpPost("unapplied-payments/{eventId:guid}/apply")]
    public Task<IReadOnlyList<UnappliedPayment>> ApplyPayment(Guid tenantId, Guid eventId, CancellationToken ct) => mediator.Send(new ApplyUnappliedPaymentCommand(tenantId, eventId), ct);
    [HttpPost("unapplied-payments/{eventId:guid}/settle")]
    public Task<IReadOnlyList<UnappliedPayment>> SettlePayment(Guid tenantId, Guid eventId, SettlePaymentRequest request, CancellationToken ct) => mediator.Send(new SettleUnappliedPaymentCommand(tenantId, eventId, request), ct);
}
