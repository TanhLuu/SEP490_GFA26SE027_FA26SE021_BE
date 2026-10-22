using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Authorize, Route("api/admin/billing/transactions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlatformTransactionLogController(PaymentAdministrationService reports) : ControllerBase
{
    [HttpGet]
    public Task<Page<TransactionLogRow>> List([FromQuery] PaymentReportQuery query, CancellationToken ct) => reports.TransactionsAsync(query, ct);
}
