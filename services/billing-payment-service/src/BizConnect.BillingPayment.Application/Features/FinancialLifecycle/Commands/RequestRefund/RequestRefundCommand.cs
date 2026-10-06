using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.RequestRefund;

public sealed record RequestRefundCommand(
    Guid InvoiceId,
    Guid TransactionId,
    RefundRequest Request) : ICommand<RefundView>;
