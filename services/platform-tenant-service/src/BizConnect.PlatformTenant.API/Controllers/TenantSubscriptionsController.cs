using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}/subscriptions")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantSubscriptionsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<SubscriptionResponse>>> GetAll(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetAll.GetAllQuery(tenantId, page, pageSize), ct));
    [HttpGet("current")]
    public async Task<ActionResult<SubscriptionResponse>> GetCurrent(Guid tenantId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetCurrent.GetCurrentQuery(tenantId), ct));
    [HttpGet("{subscriptionId:guid}")]
    public async Task<ActionResult<SubscriptionResponse>> GetById(Guid tenantId, Guid subscriptionId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetById.GetByIdQuery(tenantId, subscriptionId), ct));
    [HttpPost("renew")]
    [ProducesResponseType(typeof(SubscriptionChangeResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SubscriptionChangeResponse>> Renew(Guid tenantId, RenewSubscriptionRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new CQRS.TenantSubscriptions.Commands.Renew.RenewCommand(tenantId, request), ct);
        return CreatedAtAction(nameof(GetById), new { tenantId, subscriptionId = result.Subscription.SubscriptionId }, result);
    }

    [HttpGet("renewal-preview")]
    public async Task<ActionResult<SubscriptionRenewalPreviewResponse>> RenewalPreview(Guid tenantId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetRenewalPreview.GetRenewalPreviewQuery(tenantId), ct));
    [HttpPost("change-plan")]
    [ProducesResponseType(typeof(SubscriptionChangeResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SubscriptionChangeResponse>> ChangePlan(Guid tenantId, ChangeSubscriptionPlanRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new CQRS.TenantSubscriptions.Commands.ChangePlan.ChangePlanCommand(tenantId, request.TargetPlanVersionId, SubscriptionOperation.CHANGE_PLAN, request.AcceptRemainingTimeLoss), ct);
        return CreatedAtAction(nameof(GetById), new { tenantId, subscriptionId = result.Subscription.SubscriptionId }, result);
    }

    [HttpPost("{subscriptionId:guid}/reconcile")]
    public async Task<ActionResult<SubscriptionResponse>> Reconcile(Guid tenantId, Guid subscriptionId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Commands.Reconcile.ReconcileCommand(tenantId, subscriptionId), ct));
    [HttpPost("{subscriptionId:guid}/activate-now")]
    public async Task<ActionResult<SubscriptionResponse>> ActivateNow(Guid tenantId, Guid subscriptionId, ActivateSubscriptionNowRequest request, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Commands.ActivateNow.ActivateNowCommand(tenantId, subscriptionId, request), ct));
    [HttpPost("{subscriptionId:guid}/cancel")]
    public async Task<ActionResult<SubscriptionResponse>> Cancel(Guid tenantId, Guid subscriptionId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Commands.Cancel.CancelCommand(tenantId, subscriptionId), ct));
}

[ApiController]
[Route("api/admin/tenants/{tenantId:guid}/subscriptions")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminSubscriptionsController(IMediator mediator) : ControllerBase
{
    [HttpGet("{subscriptionId:guid}")]
    public async Task<ActionResult<SubscriptionResponse>> GetById(Guid tenantId, Guid subscriptionId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetById.GetByIdQuery(tenantId, subscriptionId), ct));
    [HttpGet]
    public async Task<ActionResult<PagedResponse<SubscriptionResponse>>> GetAll(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20) => Ok(await mediator.Send(new CQRS.AdminSubscriptions.Queries.GetAll.GetAllQuery(tenantId, page, pageSize), ct));
}
