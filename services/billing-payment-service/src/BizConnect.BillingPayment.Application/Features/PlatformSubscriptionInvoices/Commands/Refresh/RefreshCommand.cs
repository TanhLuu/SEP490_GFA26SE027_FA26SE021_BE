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

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Refresh;
public sealed record RefreshCommand(Guid Tenant, Guid Subscription, Guid InvoiceId, Guid IntentId) : ICommand<PaymentIntentView>;
public sealed class RefreshCommandHandler(MediatR.IMediator mediator, IPaymentStore storePaymentStore, TimeProvider clock, IBillingServiceActor caller) : IRequestHandler<RefreshCommand, PaymentIntentView>
{
    public async Task<PaymentIntentView> Handle(RefreshCommand command, CancellationToken ct)
    {
        var tenant = command.Tenant;
        var subscription = command.Subscription;
        var invoiceId = command.InvoiceId;
        var id = command.IntentId;
        caller.PlatformCaller(tenant, "billing.platform-subscription.pay");
        var intent = await storePaymentStore.IntentAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_INTENT_NOT_FOUND");
        var invoice = await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentInvoice.PaymentInvoiceQuery(invoiceId), ct);
        BillingActor.Require(intent.InvoiceId == invoiceId && invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION && invoice.SourceId == subscription && invoice.TenantId == tenant && invoice.PayerType == PayerType.TENANT && invoice.PayerId == tenant && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId is null, 403, "PLATFORM_PAYMENT_SOURCE_MISMATCH");
        return await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentRefreshCore.PaymentRefreshCoreCommand(intent), ct);
    }
}
