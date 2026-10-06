using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.IssueReceipt;

public sealed record IssueReceiptCommand(
    Guid InvoiceId,
    Guid TransactionId) : ICommand<ReceiptView>;
