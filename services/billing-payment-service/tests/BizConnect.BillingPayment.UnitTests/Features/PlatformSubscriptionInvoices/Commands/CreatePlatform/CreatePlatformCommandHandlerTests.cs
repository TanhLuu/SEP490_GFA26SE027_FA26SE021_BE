using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.CreatePlatform;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PlatformSubscriptionInvoices.Commands.CreatePlatform;

public sealed class CreatePlatformCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentLaunch> Pay(Invoice invoice, Guid? subscription = null, BillingServiceActor? caller = null) =>
        new CreatePlatformCommandHandler(_w.Checkout(null), caller ?? Services.Caller("platform-tenant-service", _w.Tenant, "billing.platform-subscription.pay"))
            .Handle(new(_w.Tenant, subscription ?? invoice.SourceId, invoice.InvoiceId, new(Guid.NewGuid())), default);

    [Fact]
    public async Task OpensPayOsCheckoutForSubscription()
    {
        var invoice = _w.Ledger.Add(Make.Platform(_w.Tenant));

        var launch = await Pay(invoice);

        Assert.NotNull(launch.PayUrl);
        Assert.Equal((invoice.InvoiceId, PaymentIntentStatus.PENDING), (launch.Intent.InvoiceId, launch.Intent.Status));
        Assert.Equal(2000000L, Assert.Single(_w.PayOs.Created).Amount);
    }

    [Fact]
    public Task OtherSubscriptionIsRefused() =>
        Expect.Failure(() => Pay(_w.Ledger.Add(Make.Platform(_w.Tenant)), Guid.NewGuid()), "PLATFORM_PAYMENT_SOURCE_MISMATCH");

    [Fact]
    public Task WrongServiceCallerIsForbidden() =>
        Assert.ThrowsAsync<BillingException>(() => Pay(_w.Ledger.Add(Make.Platform(_w.Tenant)), caller: Services.Caller("other-service", _w.Tenant, "billing.platform-subscription.pay")));
}
