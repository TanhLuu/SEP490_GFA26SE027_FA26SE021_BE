using BizConnect.BillingPayment.Application.Invoices;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Authorize, Route("api/admin/billing/association-revenue")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationRevenueController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<AssociationRevenueReport> Get([FromQuery] AssociationRevenueQuery query, CancellationToken ct) => mediator.Send(query, ct);
}
