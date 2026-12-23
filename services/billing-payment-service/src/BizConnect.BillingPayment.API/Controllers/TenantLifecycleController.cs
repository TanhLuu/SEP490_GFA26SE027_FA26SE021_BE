using BizConnect.BillingPayment.API.Security;
using BizConnect.BillingPayment.Application.Features.TenantLifecycle;
using BizConnect.BillingPayment.Application.Features.TenantLifecycle.Queries.GetTenantLifecycleFacts;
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
