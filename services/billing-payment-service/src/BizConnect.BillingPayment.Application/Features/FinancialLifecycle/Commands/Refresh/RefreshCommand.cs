using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Refresh;

public sealed record RefreshCommand(
    Guid Id,
    bool Recovery) : ICommand<RefundView>;
