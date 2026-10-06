using MediatR;
using CQRS = BizConnect.BillingPayment.Application.Features;
using BizConnect.BillingPayment.API.Security;
using BizConnect.BillingPayment.Application.Invoices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
[Route("api/internal/billing/membership-fee-invoices"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipFeeInvoicesController(IMediator mediator) : ControllerBase
{
    [HttpGet("by-source/{sourceId:guid}")]
    public Task<InvoiceDetail> BySource(Guid sourceId, [FromQuery] Guid tenantId, CancellationToken ct) =>
        mediator.Send(new CQRS.MembershipFeeInvoices.Queries.BySource.BySourceQuery(sourceId, tenantId), ct);
    [HttpPost]
    public async Task<ActionResult<InvoiceResultV1>> Create(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
    {
        var outcome = await mediator.Send(new CQRS.MembershipFeeInvoices.Commands.Create.CreateCommand(request), ct);
        return outcome.Created ? CreatedAtAction(nameof(InvoicesController.Get), "Invoices", new { id = outcome.Invoice.InvoiceId }, outcome.Invoice)
            : Ok(outcome.Invoice);
    }
}
