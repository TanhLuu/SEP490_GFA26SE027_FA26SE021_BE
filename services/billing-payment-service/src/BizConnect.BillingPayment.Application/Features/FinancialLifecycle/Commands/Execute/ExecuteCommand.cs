using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Execute;

public sealed record ExecuteCommand(
    Guid Id,
    bool Recovery) : ICommand<RefundView>;
