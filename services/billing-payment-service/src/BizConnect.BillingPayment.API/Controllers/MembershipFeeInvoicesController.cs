using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.Invoices;
using MediatR;
using CQRS = BizConnect.BillingPayment.Application.Features;
using BizConnect.BillingPayment.API.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
/// <summary>Cancellation only; creation and lookup use the gRPC membership fee service.</summary>
[ApiController, Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
[Route("api/internal/billing/membership-fee-invoices"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipFeeInvoicesController(IMediator mediator) : ControllerBase
{
    [HttpPost("by-source/{sourceId:guid}/cancel")]
    public async Task<PaymentCancellationView> Cancel(Guid sourceId, [FromQuery] Guid tenantId, CancelMembershipInvoice request, CancellationToken ct)
    {
        var detail = await mediator.Send(new CQRS.MembershipFeeInvoices.Queries.BySource.BySourceQuery(sourceId, tenantId), ct);
        return await mediator.Send(new CQRS.MembershipFeeInvoices.Commands.Cancel.CancelCommand(tenantId, sourceId, request.CompanyId, detail.Invoice.InvoiceId, new(request.ClientRequestId, request.Reason)), ct);
    }
}

public sealed record CancelMembershipInvoice(Guid CompanyId, Guid ClientRequestId, string Reason);
