using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.Refresh;
public sealed record RefreshCommand(Guid Id) : ICommand<PaymentIntentView>;
