using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Payments;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.Refresh;

public sealed record RefreshCommand(
    Guid Id) : ICommand<PaymentIntentView>;
