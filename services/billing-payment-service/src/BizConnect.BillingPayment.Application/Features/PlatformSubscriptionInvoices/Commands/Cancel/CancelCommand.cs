using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using MediatR;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Cancel;
public sealed record CancelCommand(Guid Tenant, Guid Subscription, Guid InvoiceId, CancelPlatformPayment Request) : ICommand<PaymentCancellationView>;
public sealed class CancelCommandHandler(MediatR.IMediator mediator, TimeProvider clock, IBillingServiceActor caller) : IRequestHandler<CancelCommand, PaymentCancellationView>
{
    public async Task<PaymentCancellationView> Handle(CancelCommand command, CancellationToken ct)
    {
        var tenant = command.Tenant;
        var subscription = command.Subscription;
        var invoiceId = command.InvoiceId;
        var request = command.Request;
        caller.PlatformCaller(tenant, "billing.platform-subscription.cancel");
        return await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelSource.PaymentCancelSourceCommand(tenant, subscription, invoiceId, request, null), ct);
    }
}
