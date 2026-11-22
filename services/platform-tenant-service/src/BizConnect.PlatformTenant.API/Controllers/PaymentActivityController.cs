using BizConnect.PlatformTenant.API.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController, Authorize(AuthenticationSchemes = BillingActivityAuthentication.SchemeName + "," + IamTenantActivityAuthentication.SchemeName)]
[Route("api/internal/payments/tenants/{id:guid}/activity")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentActivityController(MediatR.IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new Application.Features.TenantAvailability.Queries.GetTenantPaymentActivity.GetTenantPaymentActivityQuery(id), ct);
        return result is null ? NotFound() : Ok(result);
    }
}
