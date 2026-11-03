using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using MediatR;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.CreatePlatform;
public sealed class CreatePlatformCommandHandler(MediatR.IMediator mediator, TimeProvider clock, IBillingServiceActor caller) : IRequestHandler<CreatePlatformCommand, PaymentLaunch>
{
    public Task<PaymentLaunch> Handle(CreatePlatformCommand command, CancellationToken ct)
    {
        var tenant = command.Tenant;
        var subscription = command.Subscription;
        var invoiceId = command.InvoiceId;
        var request = command.Request;
        caller.PlatformCaller(tenant, "billing.platform-subscription.pay");
        BillingActor.Require(subscription != Guid.Empty, 400, "INVALID_SOURCE_ID");
        return mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCreateCore.PaymentCreateCoreCommand(invoiceId, request, tenant, subscription), ct);
    }
}
