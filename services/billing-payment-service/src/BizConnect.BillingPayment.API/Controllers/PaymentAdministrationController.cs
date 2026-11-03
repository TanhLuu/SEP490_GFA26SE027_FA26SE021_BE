using BizConnect.BillingPayment.Application.Features.PaymentAdministration;
using BizConnect.BillingPayment.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
[ApiController, Authorize, Route("api/admin/billing/transactions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlatformTransactionLogController(MediatR.IMediator reports) : ControllerBase
{
    [HttpGet]
    public Task<Page<TransactionLogRow>> List([FromQuery] PaymentReportQuery query, CancellationToken ct) => reports.Send(new BizConnect.BillingPayment.Application.Features.PaymentAdministration.Queries.PaymentAdministrationTransactions.PaymentAdministrationTransactionsQuery(query), ct);
}
