using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.CreatePlatform;

public sealed record CreatePlatformCommand(
    Guid Tenant,
    Guid Subscription,
    Guid InvoiceId,
    CreatePaymentIntent Request) : ICommand<PaymentLaunch>;
