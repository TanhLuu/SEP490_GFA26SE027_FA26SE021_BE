using BizConnect.BillingPayment.API.Security;
using BizConnect.BillingPayment.Application.Features.TenantLifecycle;
using BizConnect.BillingPayment.Application.Features.TenantLifecycle.Commands.ReconcilePayment;
using BizConnect.BillingPayment.Application.Features.TenantLifecycle.Queries.GetTenantLifecycleFacts;
using BizConnect.BillingPayment.Application.Features.TenantLifecycle.Queries.ListUnreconciledPayments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
/// <summary>Read by Platform with its machine credential; never routed for browsers by the Gateway.</summary>
[ApiController, Route("api/internal/billing/tenant-lifecycle/{tenantId:guid}")]
[Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalTenantLifecycleController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<TenantLifecycleFacts> Facts(Guid tenantId, CancellationToken ct) => mediator.Send(new GetTenantLifecycleFactsQuery(tenantId), ct);
}

/// <summary>Payments of an association that no invoice accounts for; the Super Admin settles them before closing it.</summary>
[ApiController, Authorize, Route("api/admin/billing/finance/tenants/{tenantId:guid}/unreconciled-payments"), RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UnreconciledPaymentsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<UnreconciledPayment>> List(Guid tenantId, CancellationToken ct) => mediator.Send(new ListUnreconciledPaymentsQuery(tenantId), ct);

    [HttpPost("{paymentIntentId:guid}/reconcile")]
    public Task<IReadOnlyList<UnreconciledPayment>> Reconcile(Guid tenantId, Guid paymentIntentId, ReconcilePaymentRequest request, CancellationToken ct) =>
        mediator.Send(new ReconcilePaymentCommand(tenantId, paymentIntentId, request), ct);
}
