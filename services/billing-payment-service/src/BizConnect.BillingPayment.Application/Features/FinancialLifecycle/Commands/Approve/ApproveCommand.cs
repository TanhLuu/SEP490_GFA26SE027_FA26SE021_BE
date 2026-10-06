using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Approve;

public sealed record ApproveCommand(
    Guid Id,
    bool Approve) : ICommand<RefundView>;
