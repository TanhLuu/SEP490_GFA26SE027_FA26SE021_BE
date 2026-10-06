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
    [HttpPost("invoices/{invoiceId:guid}/transactions/{transactionId:guid}/receipt")]
    public Task<ReceiptView> IssueReceipt(Guid invoiceId,Guid transactionId,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Commands.IssueReceipt.IssueReceiptCommand(invoiceId, transactionId), ct);
    [HttpGet("receipts/{id:guid}")]public Task<ReceiptView> Receipt(Guid id,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Queries.Receipt.ReceiptQuery(id), ct);
    [HttpGet("invoices/{invoiceId:guid}/receipts")]public Task<IReadOnlyList<ReceiptView>> Receipts(Guid invoiceId,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Queries.Receipts.ReceiptsQuery(invoiceId), ct);
    [HttpPost("invoices/{invoiceId:guid}/transactions/{transactionId:guid}/refunds")]
    public Task<RefundView> RequestRefund(Guid invoiceId,Guid transactionId,RefundRequest request,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Commands.RequestRefund.RequestRefundCommand(invoiceId, transactionId, request), ct);
    [HttpGet("refunds/{id:guid}")]public Task<RefundView> Refund(Guid id,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Queries.Refund.RefundQuery(id), ct);
    [HttpGet("invoices/{invoiceId:guid}/refunds")]public Task<IReadOnlyList<RefundView>> Refunds(Guid invoiceId,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Queries.Refunds.RefundsQuery(invoiceId), ct);
    [HttpPost("refunds/{id:guid}/approve")]public Task<RefundView> Approve(Guid id,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Commands.Approve.ApproveCommand(id, true), ct);
    [HttpPost("refunds/{id:guid}/reject")]public Task<RefundView> Reject(Guid id,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Commands.Reject.RejectCommand(id, false), ct);
    [HttpPost("refunds/{id:guid}/execute")]public Task<RefundView> Execute(Guid id,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Commands.Execute.ExecuteCommand(id, false), ct);
    [HttpPost("refunds/{id:guid}/refresh")]public Task<RefundView> Refresh(Guid id,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Commands.Refresh.RefreshCommand(id, true), ct);
    [HttpPost("reconciliations")]public Task<ReconciliationView> Start(ReconciliationRequest request,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Commands.Start.StartCommand(request), ct);
    [HttpGet("reconciliations/{id:guid}")]public Task<ReconciliationView> GetBatch(Guid id,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Queries.GetBatch.GetBatchQuery(id), ct);
    [HttpPost("reconciliations/{id:guid}/run")]public Task<ReconciliationView> Run(Guid id,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Commands.Run.RunCommand(id), ct);
    [HttpPost("reconciliations/{id:guid}/close")]public Task<ReconciliationView> Close(Guid id,CancellationToken ct)=>mediator.Send(new CQRS.FinancialLifecycle.Commands.Close.CloseCommand(id), ct);
}
