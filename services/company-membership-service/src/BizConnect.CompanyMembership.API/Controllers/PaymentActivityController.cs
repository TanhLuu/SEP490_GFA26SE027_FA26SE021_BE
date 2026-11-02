using BizConnect.CompanyMembership.API.Security;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPaymentActivity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize(AuthenticationSchemes = BillingActivityAuthentication.SchemeName)]
[Route("api/internal/payments/companies/{id:guid}/activity")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentActivityController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var activity = await mediator.Send(new GetPaymentActivityQuery(id), ct);
        return activity is null ? NotFound() : Ok(activity);
    }
}
