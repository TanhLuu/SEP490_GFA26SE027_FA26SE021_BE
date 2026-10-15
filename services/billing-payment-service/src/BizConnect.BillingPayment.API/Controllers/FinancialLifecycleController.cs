using MediatR;
using CQRS = BizConnect.BillingPayment.Application.Features;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.BillingPayment.API.Controllers;
[ApiController,Authorize,Route("api/billing"),RequestSizeLimit(16384)]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class FinancialLifecycleController(IMediator mediator):ControllerBase
{
    [HttpGet("invoices/{invoiceId:guid}/transactions")]
    public Task<Page<TransactionView>> Transactions(Guid invoiceId,CancellationToken ct,[FromQuery]int pageNumber=1,[FromQuery]int pageSize=20)=>
        mediator.Send(new CQRS.FinancialLifecycle.Queries.Transactions.TransactionsQuery(invoiceId, pageNumber, pageSize), ct);
    [HttpGet("invoices/{invoiceId:guid}/payment-attempts")]
    public Task<IReadOnlyList<PaymentAttemptView>> PaymentAttempts(Guid invoiceId,CancellationToken ct)=>
        mediator.Send(new CQRS.FinancialLifecycle.Queries.PaymentAttempts.PaymentAttemptsQuery(invoiceId), ct);
    [HttpPost("invoices/{invoiceId:guid}/transactions/{transactionId:guid}/receipt")]
    public Task<ReceiptView> IssueReceipt(Guid invoiceId,Guid transactionId,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Commands.IssueReceipt.IssueReceiptCommand(invoiceId, transactionId), ct);
    [HttpGet("receipts/{id:guid}")]public Task<ReceiptView> Receipt(Guid id,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Queries.Receipt.ReceiptQuery(id), ct);
    [HttpGet("invoices/{invoiceId:guid}/receipts")]public Task<IReadOnlyList<ReceiptView>> Receipts(Guid invoiceId,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Queries.Receipts.ReceiptsQuery(invoiceId), ct);
}
