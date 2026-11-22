using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Receipts.Commands.ReceiptIssueAutomatically;
public sealed record ReceiptIssueAutomaticallyCommand(Guid invoiceId, Guid transactionId) : IRequest<ReceiptView>;
