using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.UnitTests.Common;

/// <summary>Association T1 with member company C1, the platform PayOS channel and a scripted PayOS.</summary>
public sealed class PaymentWorld
{
    public readonly Guid Tenant = Guid.NewGuid();
    public readonly Guid Company = Guid.NewGuid();
    public readonly Ledger Ledger = new();
    public readonly PayOs PayOs = new();
    public readonly FixedClock Clock = new();
    public readonly PaymentChannel Channel = Make.PayOsChannel();

    public PaymentWorld() => Ledger.Channels[Channel.PaymentChannelId] = Channel;

    public PaymentDestinationActions Destinations() => new(Ledger, new PayOsRuntime(), new MerchantSource());
    public PaymentSettlementActions Settlement() => new(Ledger, Ledger, PayOs, Clock, Destinations());
    public PaymentCheckoutActions Checkout(BillingIdentity? who) =>
        new(Ledger, Ledger, Who.Actor(who), new PayOsRuntime(), PayOs, Clock, new OpenActivity(), Destinations(), Settlement());
    public PaymentCancellationActions Cancellation(BillingIdentity? who) => new(Ledger, Ledger, PayOs, Who.Actor(who), Clock, Destinations(), Settlement());
    public InvoiceDetailActions Details() => new(Ledger);

    /// <summary>T1's ACTIVE default receiving account.</summary>
    public TenantPaymentConfiguration Receiving()
    {
        var config = Make.Configuration(Tenant, Channel.PaymentChannelId);
        Ledger.Configurations[config.TenantPaymentConfigurationId] = config;
        return config;
    }

    public Invoice MemberInvoice(decimal total = 500000m, InvoiceStatus status = InvoiceStatus.ISSUED, DateTimeOffset? due = null) =>
        Ledger.Add(Make.Membership(Tenant, Company, total, status, due));

    public PaymentIntent Attempt(Invoice invoice, PaymentIntentStatus status = PaymentIntentStatus.PENDING) =>
        Ledger.Add(Make.Intent(invoice, Channel.PaymentChannelId, status));

    /// <summary>Platform invoice 2,000,000 of T1 with one PENDING PayOS checkout.</summary>
    public (Invoice Invoice, PaymentIntent Intent) PlatformCheckout()
    {
        var invoice = Ledger.Add(Make.Platform(Tenant));
        return (invoice, Attempt(invoice));
    }
}
