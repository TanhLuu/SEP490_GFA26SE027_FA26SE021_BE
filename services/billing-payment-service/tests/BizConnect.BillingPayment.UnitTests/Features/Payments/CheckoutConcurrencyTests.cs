using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments;

public sealed class CheckoutConcurrencyTests
{
    [Fact]
    public async Task CancellationDoesProviderIoOutsideTransactionAndReplaysClosedOrders()
    {
        var w = new PaymentWorld();
        var (invoice, intent) = w.PlatformCheckout();
        var closed = false;
        var cancels = 0;
        w.PayOs.Query = order => { Assert.Equal(0, w.Ledger.TransactionDepth); return new(order, (long)invoice.TotalAmount, 0, closed ? "CANCELLED" : "PENDING", null, null); };
        w.PayOs.Cancel = order => { Assert.Equal(0, w.Ledger.TransactionDepth); closed = true; cancels++; return new(order, (long)invoice.TotalAmount, 0, "CANCELLED", null, null); };
        var operation = new CancelPlatformPayment(Guid.NewGuid(), "cancel");
        var service = w.Cancellation(null);
        await service.CancelSourceAsync(w.Tenant, invoice.SourceId, invoice.InvoiceId, operation, null, default);
        await service.CancelSourceAsync(w.Tenant, invoice.SourceId, invoice.InvoiceId, operation, null, default);
        Assert.Equal(InvoiceStatus.VOID, invoice.Status);
        Assert.Equal(PaymentIntentStatus.CANCELLED, intent.Status);
        Assert.Equal(1, cancels);
        Assert.Single(w.Ledger.History);
    }

    [Fact]
    public async Task PaymentCommittedDuringProviderIoCannotBeVoided()
    {
        var w = new PaymentWorld();
        var (invoice, intent) = w.PlatformCheckout();
        w.PayOs.Query = order =>
        {
            invoice.Status = InvoiceStatus.PAID;
            invoice.PaidAmount = invoice.TotalAmount;
            intent.Status = PaymentIntentStatus.SUCCEEDED;
            intent.ProviderAmountPaid = invoice.TotalAmount;
            return new(order, (long)invoice.TotalAmount, 0, "CANCELLED", null, null);
        };
        await Assert.ThrowsAsync<BillingException>(() => w.Cancellation(null).CancelSourceAsync(w.Tenant, invoice.SourceId,
            invoice.InvoiceId, new(Guid.NewGuid(), "cancel"), null, default));
        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
        Assert.Equal(invoice.TotalAmount, invoice.PaidAmount);
        Assert.Empty(w.Ledger.History);
    }

    [Fact]
    public async Task CheckoutCreatedDuringCancellationRequiresFreshEvidence()
    {
        var w = new PaymentWorld();
        var (invoice, _) = w.PlatformCheckout();
        w.PayOs.Query = order => new(order, (long)invoice.TotalAmount, 0, "PENDING", null, null);
        w.PayOs.Cancel = order =>
        {
            w.Ledger.Add(Make.Intent(invoice, w.Platform.PayoutAccountId, order: 654321));
            return new(order, (long)invoice.TotalAmount, 0, "CANCELLED", null, null);
        };
        var error = await Assert.ThrowsAsync<BillingException>(() => w.Cancellation(null).CancelSourceAsync(w.Tenant,
            invoice.SourceId, invoice.InvoiceId, new(Guid.NewGuid(), "cancel"), null, default));
        Assert.Equal("SUBSCRIPTION_PAYMENT_CANCELLATION_PENDING", error.Code);
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
        Assert.Empty(w.Ledger.History);
    }

    [Fact]
    public async Task InterruptedProviderBatchCanRetryWithoutVoidingPartially()
    {
        var w = new PaymentWorld();
        var (invoice, first) = w.PlatformCheckout();
        w.Ledger.Add(Make.Intent(invoice, w.Platform.PayoutAccountId, order: 654321));
        var closed = new HashSet<long>();
        var fail = true;
        w.PayOs.Query = order =>
        {
            if (order == 654321 && fail) throw new BillingException(503, "PAYOS_TIMEOUT");
            return new(order, (long)invoice.TotalAmount, 0, closed.Contains(order) ? "CANCELLED" : "PENDING", null, null);
        };
        w.PayOs.Cancel = order => { closed.Add(order); return new(order, (long)invoice.TotalAmount, 0, "CANCELLED", null, null); };
        var request = new CancelPlatformPayment(Guid.NewGuid(), "cancel");
        await Assert.ThrowsAsync<BillingException>(() => w.Cancellation(null).CancelSourceAsync(w.Tenant, invoice.SourceId, invoice.InvoiceId, request, null, default));
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
        Assert.Equal(PaymentIntentStatus.PENDING, first.Status);
        fail = false;
        await w.Cancellation(null).CancelSourceAsync(w.Tenant, invoice.SourceId, invoice.InvoiceId, request, null, default);
        Assert.Equal(InvoiceStatus.VOID, invoice.Status);
        Assert.All(w.Ledger.Intents.Values, intent => Assert.Equal(PaymentIntentStatus.CANCELLED, intent.Status));
        Assert.Equal(2, closed.Count);
    }

    [Fact]
    public async Task ProviderCreateRunsWithoutTransactionAndCannotOverwriteConcurrentSettlement()
    {
        var w = new PaymentWorld();
        var invoice = w.Ledger.Add(Make.Platform(w.Tenant));
        w.PayOs.Creating = () =>
        {
            Assert.Equal(0, w.Ledger.TransactionDepth);
            var intent = Assert.Single(w.Ledger.Intents.Values);
            intent.Status = PaymentIntentStatus.SUCCEEDED;
            invoice.Status = InvoiceStatus.PAID;
            invoice.PaidAmount = invoice.TotalAmount;
        };
        var result = await w.Checkout(null).CreateAsync(invoice.InvoiceId, new(Guid.NewGuid()), w.Tenant, invoice.SourceId, default);
        Assert.Equal(PaymentIntentStatus.SUCCEEDED, result.Intent.Status);
        Assert.Null(result.PayUrl);
        Assert.Single(w.PayOs.Created);
    }
}
