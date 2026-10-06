using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Commands.Start;

public sealed record StartCommand(
    ReconciliationRequest Request) : ICommand<ReconciliationView>;
