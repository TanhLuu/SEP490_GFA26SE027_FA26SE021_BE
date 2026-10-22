using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Authorize, Route("api/billing/reconciliation")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationReconciliationController(AssociationPaymentReconciliation reconciliation) : ControllerBase
{
    [HttpGet]
    public Task<Page<AssociationReconciliationRow>> List([FromQuery] PaymentReportQuery query, CancellationToken ct) => reconciliation.ListAsync(query, ct);
    [HttpPost("{invoiceId:guid}/synchronize"), RequestSizeLimit(4096)]
    public Task<AssociationReconciliationRow> Synchronize(Guid invoiceId, [FromQuery] Guid? tenantId, CancellationToken ct) => reconciliation.SynchronizeAsync(invoiceId, tenantId, ct);
}
