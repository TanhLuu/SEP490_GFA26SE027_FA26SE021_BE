using MediatR;
using CQRS = BizConnect.BillingPayment.Application.Features;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Authorize, Route("api/billing/invoices"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InvoicesController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<BizConnect.BillingPayment.Application.Configuration.Page<InvoiceResultV1>> List([FromQuery] InvoiceQuery query, CancellationToken ct) => mediator.Send(new CQRS.Invoices.Queries.List.ListQuery(query), ct);
    [HttpGet("{id:guid}")] public Task<InvoiceDetail> Get(Guid id, [FromQuery] Guid? tenantId, CancellationToken ct) => mediator.Send(new CQRS.Invoices.Queries.Get.GetQuery(id, tenantId), ct);
    [HttpGet("by-source/{sourceType}/{sourceId:guid}")]
    public Task<InvoiceDetail> BySource(InvoiceSourceType sourceType, Guid sourceId, [FromQuery] Guid? tenantId, CancellationToken ct) => mediator.Send(new CQRS.Invoices.Queries.BySource.BySourceQuery(sourceType, sourceId, tenantId), ct);
    [HttpPost("{id:guid}/issue")] public Task<InvoiceResultV1> Issue(Guid id, [FromQuery] Guid tenantId, InvoiceAction request, CancellationToken ct) =>
        mediator.Send(new CQRS.Invoices.Commands.Issue.IssueCommand(tenantId, id, InvoiceStatus.ISSUED, request), ct);
    [HttpPost("{id:guid}/void")] public Task<InvoiceResultV1> Void(Guid id, [FromQuery] Guid tenantId, InvoiceAction request, CancellationToken ct) =>
        mediator.Send(new CQRS.Invoices.Commands.Void.VoidCommand(tenantId, id, InvoiceStatus.VOID, request), ct);
    [HttpPost("{id:guid}/mark-overdue")] public Task<InvoiceResultV1> MarkOverdue(Guid id, [FromQuery] Guid tenantId, InvoiceAction request, CancellationToken ct) =>
        mediator.Send(new CQRS.Invoices.Commands.MarkOverdue.MarkOverdueCommand(tenantId, id, InvoiceStatus.OVERDUE, request), ct);
}
