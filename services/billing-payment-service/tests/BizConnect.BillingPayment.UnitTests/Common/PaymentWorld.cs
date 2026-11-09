using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.UnitTests.Common;

/// <summary>Association T1 with member company C1, the platform payout account and a scripted PayOS.</summary>
public sealed class PaymentWorld
{
    public readonly Guid Tenant = Guid.NewGuid();
    public readonly Guid Company = Guid.NewGuid();
    public readonly Ledger Ledger = new();
    public readonly PayOs PayOs = new();
    public readonly FixedClock Clock = new();
    public readonly PayoutAccount Platform = Make.Account(null, "PLATFORM-CLIENT");

    public PaymentWorld() => Ledger.Accounts.Add(Platform);

    public PaymentDestinationActions Destinations() => new(new PayOsRuntime(), new PayoutSource(Ledger));
    public PaymentSettlementActions Settlement() => new(Ledger, Ledger, PayOs, Clock, Destinations());
    public PaymentCheckoutActions Checkout(BillingIdentity? who) =>
        new(Ledger, Ledger, Who.Actor(who), new PayOsRuntime(), PayOs, Clock, new OpenActivity(), Destinations(), Settlement());
    public PaymentCancellationActions Cancellation(BillingIdentity? who) => new(Ledger, Ledger, PayOs, Who.Actor(who), Clock, Destinations(), Settlement());
    public InvoiceDetailActions Details() => new(Ledger);

    /// <summary>T1's ACTIVE payout account.</summary>
    public PayoutAccount Receiving()
    {
        var account = Make.Account(Tenant, "MERCHANT-T1");
        Ledger.Accounts.Add(account);
        return account;
    }

    public Invoice MemberInvoice(decimal total = 500000m, InvoiceStatus status = InvoiceStatus.ISSUED, DateTimeOffset? due = null) =>
        Ledger.Add(Make.Membership(Tenant, Company, total, status, due));

    public PaymentIntent Attempt(Invoice invoice, PaymentIntentStatus status = PaymentIntentStatus.PENDING) =>
        Ledger.Add(Make.Intent(invoice, Platform.PayoutAccountId, status));

    /// <summary>Platform invoice 2,000,000 of T1 with one PENDING PayOS checkout.</summary>
    public (Invoice Invoice, PaymentIntent Intent) PlatformCheckout()
    {
        var invoice = Ledger.Add(Make.Platform(Tenant));
        return (invoice, Attempt(invoice));
    }
}
