using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}/subscriptions")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantSubscriptionsController(SubscriptionService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<SubscriptionResponse>>> GetAll(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20) =>
        Ok(await service.GetPageAsync(tenantId, page, pageSize, ct));

    [HttpGet("current")]
    public async Task<ActionResult<SubscriptionResponse>> GetCurrent(Guid tenantId, CancellationToken ct) => Ok(await service.GetCurrentAsync(tenantId, ct));

    [HttpGet("{subscriptionId:guid}")]
    public async Task<ActionResult<SubscriptionResponse>> GetById(Guid tenantId, Guid subscriptionId, CancellationToken ct) => Ok(await service.GetAsync(tenantId, subscriptionId, ct));

    [HttpPost("renew")]
    [ProducesResponseType(typeof(SubscriptionChangeResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SubscriptionChangeResponse>> Renew(Guid tenantId, RenewSubscriptionRequest request, CancellationToken ct)
    {
        var result = await service.CreateNextAsync(tenantId, request.TargetPlanVersionId, SubscriptionOperation.RENEW, ct);
        return CreatedAtAction(nameof(GetById), new { tenantId, subscriptionId = result.Subscription.SubscriptionId }, result);
    }

    [HttpPost("change-plan")]
    [ProducesResponseType(typeof(SubscriptionChangeResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SubscriptionChangeResponse>> ChangePlan(Guid tenantId, ChangeSubscriptionPlanRequest request, CancellationToken ct)
    {
        var result = await service.CreateNextAsync(tenantId, request.TargetPlanVersionId, SubscriptionOperation.CHANGE_PLAN, ct);
        return CreatedAtAction(nameof(GetById), new { tenantId, subscriptionId = result.Subscription.SubscriptionId }, result);
    }

    [HttpPost("{subscriptionId:guid}/cancel")]
    public async Task<ActionResult<SubscriptionResponse>> Cancel(Guid tenantId, Guid subscriptionId, CancelSubscriptionRequest request, CancellationToken ct) =>
        Ok(await service.CancelAsync(tenantId, subscriptionId, request, ct));
}

[ApiController]
[Route("api/admin/tenants/{tenantId:guid}/subscriptions")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminSubscriptionsController(SubscriptionService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<SubscriptionResponse>>> GetAll(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20) =>
        Ok(await service.GetPageAsync(tenantId, page, pageSize, ct));
}
