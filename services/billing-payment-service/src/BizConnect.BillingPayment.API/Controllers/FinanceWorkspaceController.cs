using BizConnect.BillingPayment.Application.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Authorize, Route("api/admin/billing/finance/invoices")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FinanceWorkspaceController(FinanceWorkspaceService finance) : ControllerBase
{
    [HttpGet]
    public Task<FinanceInvoicePage> List([FromQuery] FinanceInvoiceQuery query, CancellationToken ct) => finance.ListAsync(query, ct);
    [HttpGet("{id:guid}")]
    public Task<FinanceInvoiceDetail> Detail(Guid id, CancellationToken ct, [FromQuery] int attemptPage = 1,
        [FromQuery] int transactionPage = 1, [FromQuery] int pageSize = 20) => finance.DetailAsync(id, attemptPage, transactionPage, pageSize, ct);
}
