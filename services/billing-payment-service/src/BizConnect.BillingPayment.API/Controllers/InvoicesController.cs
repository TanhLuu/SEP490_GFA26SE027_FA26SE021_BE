using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Authorize, Route("api/billing/invoices"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InvoicesController(InvoiceService service) : ControllerBase
{
    [HttpGet] public Task<BizConnect.BillingPayment.Application.Configuration.Page<InvoiceResultV1>> List([FromQuery] InvoiceQuery query, CancellationToken ct) => service.ListAsync(query, ct);
    [HttpGet("{id:guid}")] public Task<InvoiceDetail> Get(Guid id, [FromQuery] Guid? tenantId, CancellationToken ct) => service.GetAsync(id, tenantId, ct);
    [HttpGet("by-source/{sourceType}/{sourceId:guid}")]
    public Task<InvoiceDetail> BySource(InvoiceSourceType sourceType, Guid sourceId, [FromQuery] Guid? tenantId, CancellationToken ct) => service.SourceAsync(sourceType, sourceId, tenantId, ct);
    [HttpPost("{id:guid}/issue")] public Task<InvoiceResultV1> Issue(Guid id, [FromQuery] Guid tenantId, InvoiceAction request, CancellationToken ct) =>
        service.ActAsync(tenantId, id, InvoiceStatus.ISSUED, request, ct);
    [HttpPost("{id:guid}/void")] public Task<InvoiceResultV1> Void(Guid id, [FromQuery] Guid tenantId, InvoiceAction request, CancellationToken ct) =>
        service.ActAsync(tenantId, id, InvoiceStatus.VOID, request, ct);
    [HttpPost("{id:guid}/mark-overdue")] public Task<InvoiceResultV1> MarkOverdue(Guid id, [FromQuery] Guid tenantId, InvoiceAction request, CancellationToken ct) =>
        service.ActAsync(tenantId, id, InvoiceStatus.OVERDUE, request, ct);
}
