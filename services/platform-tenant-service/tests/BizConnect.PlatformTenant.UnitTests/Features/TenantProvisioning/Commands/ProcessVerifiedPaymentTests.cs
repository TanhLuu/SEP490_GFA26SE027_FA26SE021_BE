using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.ProcessVerifiedPayment;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantProvisioning.Commands;

// FN-012-03 Track and complete activation
public sealed class ProcessVerifiedPaymentTests
{
    private readonly FakeActivation _store = new();
    private readonly FakeStorageProvisioner _storage = new();
    private readonly TestClock _clock = new();
    private TenantProvisioningActions Actions() => new(_store,_store,_storage,_clock);
    private readonly FakeSubscriptions _subscriptions = new();
    private PlatformSubscriptionPaymentVerified Payment() => new(Guid.NewGuid(),Guid.NewGuid(),TestData.TenantId,_store.Row.Subscriptions[0].SubscriptionId,TestData.Now,TestData.Now,"verified-bank-reference");

    private Task<VerifiedPaymentPersistenceResult> Process(PlatformSubscriptionPaymentVerified payment, string payload = "{}") =>
        new ProcessVerifiedPaymentCommandHandler(_store, _store, new(_subscriptions, _subscriptions, _subscriptions, _subscriptions), Actions()).Handle(new(payment, payload, TestData.Now), default);

    [Fact, UnitCase("FN-012-03", "UTCID11", "N", Pre = "Tenant PENDING with an unpaid initial term", Input = "Verified payment event, then the same event again",
        Return = "Invoice recorded; tenant PROVISIONING; inbox PROCESSED; replay is a duplicate", Exception = "None")]
    public async Task FN012_03_UTCID11_RecordsVerifiedInvoiceAndDeduplicatesReplay()
    {
        var payment = Payment();

        var result = await Process(payment);

        Assert.False(result.WasDuplicateEvent);
        Assert.False(result.WasAlreadyHandled);
        Assert.Equal((TenantStatus.PROVISIONING, payment.InvoiceId), (_store.Row.Status, result.Subscription.BillingInvoiceId));
        Assert.Equal(InboxMessageStatus.PROCESSED, Assert.Single(_store.Inbox).Status);
        Assert.Equal(1, _store.Saves);

        var replay = await Process(payment);

        Assert.True(replay.WasDuplicateEvent);
        Assert.True(replay.WasAlreadyHandled);
        Assert.Single(_store.Inbox);
        Assert.Equal(1, _store.Saves);
    }
}
