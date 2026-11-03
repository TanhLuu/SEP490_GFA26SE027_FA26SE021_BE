using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController, Authorize(AuthenticationSchemes = BillingActivityAuthentication.SchemeName + "," + IamTenantActivityAuthentication.SchemeName)]
[Route("api/internal/payments/tenants/{id:guid}/activity")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentActivityController(MediatR.IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new Application.Features.TenantAvailability.Queries.GetPaymentActivity.GetPaymentActivityQuery(id), ct);
        return result is null ? NotFound() : Ok(result);
    }
}
