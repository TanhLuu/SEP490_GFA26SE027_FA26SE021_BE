

using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;

using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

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
    public async Task<ActionResult<PagedResponse<SubscriptionResponse>>> GetAll(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetTenantSubscriptions.GetTenantSubscriptionsQuery(tenantId, page, pageSize), ct));
    [HttpGet("current")]
    public async Task<ActionResult<SubscriptionResponse>> GetCurrent(Guid tenantId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetCurrentTenantSubscription.GetCurrentTenantSubscriptionQuery(tenantId), ct));
    [HttpGet("{subscriptionId:guid}")]
    public async Task<ActionResult<SubscriptionResponse>> GetById(Guid tenantId, Guid subscriptionId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetTenantSubscription.GetTenantSubscriptionQuery(tenantId, subscriptionId), ct));
    [HttpPost("renew")]
    [ProducesResponseType(typeof(SubscriptionChangeResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SubscriptionChangeResponse>> Renew(Guid tenantId, RenewSubscriptionRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new CQRS.TenantSubscriptions.Commands.RenewTenantSubscription.RenewTenantSubscriptionCommand(tenantId, request), ct);
        return CreatedAtAction(nameof(GetById), new { tenantId, subscriptionId = result.Subscription.SubscriptionId }, result);
    }

    [HttpGet("renewal-preview")]
    public async Task<ActionResult<SubscriptionRenewalPreviewResponse>> RenewalPreview(Guid tenantId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetSubscriptionRenewalPreview.GetSubscriptionRenewalPreviewQuery(tenantId), ct));
    [HttpPost("change-plan")]
    [ProducesResponseType(typeof(SubscriptionChangeResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SubscriptionChangeResponse>> ChangePlan(Guid tenantId, ChangeSubscriptionPlanRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new CQRS.TenantSubscriptions.Commands.ChangeTenantSubscriptionPlan.ChangeTenantSubscriptionPlanCommand(tenantId, request.TargetPlanVersionId, SubscriptionOperation.CHANGE_PLAN, request.AcceptRemainingTimeLoss), ct);
        return CreatedAtAction(nameof(GetById), new { tenantId, subscriptionId = result.Subscription.SubscriptionId }, result);
    }

    [HttpPost("{subscriptionId:guid}/reconcile")]
    public async Task<ActionResult<SubscriptionResponse>> Reconcile(Guid tenantId, Guid subscriptionId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Commands.ReconcileTenantSubscription.ReconcileTenantSubscriptionCommand(tenantId, subscriptionId), ct));
    [HttpPost("{subscriptionId:guid}/activate-now")]
    public async Task<ActionResult<SubscriptionResponse>> ActivateNow(Guid tenantId, Guid subscriptionId, ActivateSubscriptionNowRequest request, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Commands.ActivateTenantSubscriptionNow.ActivateTenantSubscriptionNowCommand(tenantId, subscriptionId, request), ct));
    [HttpPost("{subscriptionId:guid}/cancel")]
    public async Task<ActionResult<SubscriptionResponse>> Cancel(Guid tenantId, Guid subscriptionId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Commands.CancelTenantSubscription.CancelTenantSubscriptionCommand(tenantId, subscriptionId), ct));
}
