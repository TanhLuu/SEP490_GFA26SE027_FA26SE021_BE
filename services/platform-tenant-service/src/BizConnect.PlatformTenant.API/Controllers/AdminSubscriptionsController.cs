

using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;

using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/tenants/{tenantId:guid}/subscriptions")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminSubscriptionsController(IMediator mediator) : ControllerBase
{
    [HttpGet("{subscriptionId:guid}")]
    public async Task<ActionResult<SubscriptionResponse>> GetById(Guid tenantId, Guid subscriptionId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetTenantSubscription.GetTenantSubscriptionQuery(tenantId, subscriptionId), ct));
    [HttpPost("{subscriptionId:guid}/cancel")]
    public async Task<ActionResult<SubscriptionResponse>> Cancel(Guid tenantId, Guid subscriptionId, CancellationToken ct) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Commands.CancelSubscriptionForAssociation.CancelSubscriptionForAssociationCommand(tenantId, subscriptionId), ct));
    [HttpGet]
    public async Task<ActionResult<PagedResponse<SubscriptionResponse>>> GetAll(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20) => Ok(await mediator.Send(new CQRS.TenantSubscriptions.Queries.GetAdminTenantSubscriptions.GetAdminTenantSubscriptionsQuery(tenantId, page, pageSize), ct));
}
