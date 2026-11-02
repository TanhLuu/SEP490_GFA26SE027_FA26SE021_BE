using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.API.Security;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
/// <summary>Event fees for Community & Event: price check before publishing, invoice per paid registration, settlement read.</summary>
[ApiController, Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
[Route("api/internal/billing/event-fees"), RequestSizeLimit(524288)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EventFeeInvoicesController(IMediator mediator, MediatR.IMediator payments, IBillingServiceActor caller) : ControllerBase
{
    [HttpGet("events/{eventId:guid}/configuration")]
    public Task<EventFeeConfigurationV1> Configuration(Guid eventId, [FromQuery] Guid tenantId, CancellationToken ct) => mediator.Send(new EventFeeConfigurationQuery(tenantId, eventId), ct);
    [HttpPost("invoices")]
    public async Task<ActionResult<InvoiceResultV1>> Create(EventFeeInvoiceRequestV1 request, CancellationToken ct)
    {
        var outcome = await mediator.Send(new CreateEventFeeInvoiceCommand(request), ct);
        return outcome.Created ? StatusCode(201, outcome.Invoice) : Ok(outcome.Invoice);
    }

    public sealed record CancelFeesRequest(Guid TenantId, Guid OperationId, IReadOnlyList<Guid> RegistrationIds);
    [HttpPost("cancel-unpaid")]
    public async Task<IActionResult> CancelUnpaid(CancelFeesRequest request, CancellationToken ct)
    {
        await payments.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelEventFees.PaymentCancelEventFeesCommand(request.TenantId, request.OperationId, request.RegistrationIds, caller), ct);
        return NoContent();
    }

    [HttpGet("invoices/by-source/{registrationId:guid}")]
    public async Task<InvoiceResultV1> BySource(Guid registrationId, [FromQuery] Guid tenantId, CancellationToken ct)
    {
        await payments.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentReconcileEventFee.PaymentReconcileEventFeeCommand(tenantId, registrationId, caller), ct);
        return await mediator.Send(new EventFeeInvoiceBySourceQuery(registrationId, tenantId), ct);
    }
}
