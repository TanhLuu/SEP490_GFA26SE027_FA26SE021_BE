using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Reject;

public sealed record RejectCommand(
    Guid Id,
    bool Approve) : ICommand<RefundView>;
