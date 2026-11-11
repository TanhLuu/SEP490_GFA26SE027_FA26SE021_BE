using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SubscriptionInvoices;

namespace BizConnect.PlatformTenant.UnitTests.Features.SubscriptionInvoices;

// FN-016-03 Reconcile, activate immediately or cancel a term based on conditions
public sealed class SubscriptionInvoiceSynchronizationTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly TenantSubscription _term;
    private readonly FakeSubscriptionInvoiceSource _source;
    public SubscriptionInvoiceSynchronizationTests()
    {
        _term = TestData.Term(_store.Tenant!, _store.Version, paid: false);
        _store.Registration!.SelectInitialPlan(_term.PlanVersionId, TestData.AccountId, TestData.Now);
        _source = new(_term);
    }

    private Task Synchronize() =>
        new SubscriptionInvoiceSynchronization(_source, _store, new TestClock()).SynchronizeAsync(TestData.TenantId, _term.SubscriptionId, _source.Result.InvoiceId, default);

    [Fact, UnitCase("FN-016-03", "UTCID07", "N", Pre = "Unpaid initial term; matching VOID invoice", Input = "Invoice synchronization; then replay the same request",
        Return = "Term cancelled; initial plan selection released; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN016_03_UTCID07_VoidedInvoiceCancelsUnpaidTermIdempotently()
    {
        await Synchronize();

        Assert.Equal(TenantSubscriptionStatus.CANCELLED, _term.Status);
        Assert.Null(_store.Registration!.RequestedPlanVersionId);
        Assert.Equal(1, _store.Saves);
        var version = _term.Version;

        await Synchronize();

        Assert.Equal(version, _term.Version);
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, _term.Status);
    }

    [Fact, UnitCase("FN-016-03", "UTCID18", "A", Pre = "Billing invoice belongs to another tenant", Input = "Invoice synchronization",
        Return = "No tenant write", Exception = "ConflictException")]
    public async Task FN016_03_UTCID18_RejectsForeignTenantInvoice()
    {
        _source.Result = _source.Result with
        {
            TenantId = Guid.NewGuid()
        };

        await Assert.ThrowsAsync<ConflictException>(() => Synchronize());
        Assert.Equal(0, _store.Locks);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, _term.Status);
    }

    [Fact, UnitCase("FN-016-03", "UTCID19", "A", Pre = "VOID invoice has collected money", Input = "Invoice synchronization",
        Return = "Term not cancelled", Exception = "ConflictException")]
    public async Task FN016_03_UTCID19_CollectedInvoiceCannotCancelTerm()
    {
        _source.Result = _source.Result with
        {
            PaidAmount = 1
        };

        await Assert.ThrowsAsync<ConflictException>(() => Synchronize());
        Assert.Equal(0, _store.Saves);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, _term.Status);
    }

    [Fact, UnitCase("FN-016-03", "UTCID08", "N", Pre = "Invoice is not VOID", Input = "Invoice synchronization",
        Return = "No cancellation write", Exception = "None")]
    public async Task FN016_03_UTCID08_PaidInvoiceDoesNotOpenCancellationTransaction()
    {
        _source.Result = _source.Result with
        {
            Status = "PAID"
        };

        await Synchronize();

        Assert.Equal(0, _store.Locks);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, _term.Status);
    }
}
