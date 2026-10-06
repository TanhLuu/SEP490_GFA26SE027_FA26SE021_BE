using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.Create;

public sealed record CreateCommand(
    Guid InvoiceId,
    CreatePaymentIntent Request) : ICommand<PaymentLaunch>;
