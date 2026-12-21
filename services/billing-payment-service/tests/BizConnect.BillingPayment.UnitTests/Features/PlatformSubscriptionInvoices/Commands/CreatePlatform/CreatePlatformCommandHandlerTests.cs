using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.CreatePlatform;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PlatformSubscriptionInvoices.Commands.CreatePlatform;

/// <summary>
/// Platform Tenant opens the PayOS checkout of a subscription invoice it owns; the money goes to the platform's active account.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreatePlatformCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentLaunch> Pay(Invoice invoice, Guid? subscription = null, BillingServiceActor? caller = null) =>
        new CreatePlatformCommandHandler(_w.Checkout(null), caller ?? Services.Caller("platform-tenant-service", _w.Tenant, "billing.platform-subscription.pay"))
            .Handle(new(_w.Tenant, subscription ?? invoice.SourceId, invoice.InvoiceId, new(Guid.NewGuid())), default);

    private async Task Refused(Invoice invoice, string code, Guid? subscription = null, BillingServiceActor? caller = null)
    {
        await Expect.Failure(() => Pay(invoice, subscription, caller), code);
        Assert.Empty(_w.Ledger.Intents);
        Assert.Empty(_w.PayOs.Created);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task OpensCheckoutIntoThePlatformAccount()
    {
        var invoice = _w.Ledger.Add(Make.Platform(_w.Tenant));

        var launch = await Pay(invoice);

        Assert.NotNull(launch.PayUrl);
        Assert.Equal((invoice.InvoiceId, PaymentIntentStatus.PENDING), (launch.Intent.InvoiceId, launch.Intent.Status));
        Assert.Equal(2000000L, Assert.Single(_w.PayOs.Created).Amount);
        Assert.Equal(_w.Platform.PayoutAccountId, Assert.Single(_w.Ledger.Intents.Values).PayoutAccountId);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task InvoiceOfAnotherAssociationIsRefused() =>
        Refused(_w.Ledger.Add(Make.Platform(Guid.NewGuid())), "PLATFORM_PAYMENT_SOURCE_MISMATCH");

    [Trait("Type", "A")]
    [Fact]
    public Task NoActivePlatformAccountMeansNoCheckout()
    {
        _w.Platform.Status = ActiveStatus.INACTIVE;
        return Refused(_w.Ledger.Add(Make.Platform(_w.Tenant)), "PAYOS_CHANNEL_NOT_ACTIVE");
    }
}
