using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.Create;
public sealed record CreateCommand(Guid InvoiceId, CreatePaymentIntent Request) : ICommand<PaymentLaunch>;
