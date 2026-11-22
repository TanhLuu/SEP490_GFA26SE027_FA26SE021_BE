using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.Tenants.Queries.SearchFinanceTenants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController, Route("api/internal/billing/tenant-search")]
[Authorize(AuthenticationSchemes = BillingActivityAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalFinanceTenantsController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<Guid>> Search([FromQuery] string search, CancellationToken ct) =>
        mediator.Send(new SearchFinanceTenantsQuery(search), ct);
}
