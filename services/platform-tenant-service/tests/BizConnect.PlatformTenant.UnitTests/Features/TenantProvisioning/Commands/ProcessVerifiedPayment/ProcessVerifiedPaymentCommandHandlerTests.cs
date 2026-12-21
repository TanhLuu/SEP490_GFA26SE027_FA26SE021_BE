using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.ProcessVerifiedPayment;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantProvisioning.Commands.ProcessVerifiedPayment;

/// <summary>
/// Apply a verified invoice once and reject mismatched replays or incompatible tenant states.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ProcessVerifiedPaymentCommandHandlerTests
{
    private readonly FakeActivation _store = new();
    private readonly FakeStorageProvisioner _storage = new();
    private readonly TestClock _clock = new();
    private TenantProvisioningActions Actions() => new(_store,_store,_storage,_clock);
    private readonly FakeSubscriptions _subscriptions = new();
    private PlatformSubscriptionPaymentVerified Payment() => new(Guid.NewGuid(),Guid.NewGuid(),TestData.TenantId,_store.Row.Subscriptions[0].SubscriptionId,TestData.Now,TestData.Now,"verified-bank-reference");

    private Task<VerifiedPaymentPersistenceResult> Process(PlatformSubscriptionPaymentVerified payment, string payload = "{}") =>
        new ProcessVerifiedPaymentCommandHandler(_store, _store, new(_subscriptions, _subscriptions, _subscriptions, _subscriptions), Actions()).Handle(new(payment, payload, TestData.Now), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RecordsVerifiedInvoiceAndDeduplicatesReplay()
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

    [Trait("Type", "A")]
    [Fact]
    public async Task PaymentsCannotBeAppliedToClosedTenant()
    {
        var payment = Payment();
        _store.Row.Status = TenantStatus.CLOSED;
        await Assert.ThrowsAsync<ConflictException>(() => Process(payment));
    }

    [Trait("Type", "N")]
    [Theory]
    [InlineData(SubscriptionOperation.RENEW, TenantStatus.SUSPENDED)]
    [InlineData(SubscriptionOperation.CHANGE_PLAN, TenantStatus.ACTIVE)]
    public async Task ScheduledPaymentRecordsInvoiceWithoutActivatingEarly(SubscriptionOperation operation, TenantStatus status)
    {
        _store.Row.Status = status;
        var term = _store.Row.Subscriptions[0];
        term.Operation = operation;
        term.StartsAt = TestData.Now.AddDays(1);
        var payment = Payment();

        await Process(payment);

        Assert.Equal(payment.InvoiceId, term.BillingInvoiceId);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, term.Status);
        Assert.Equal(status, _store.Row.Status);
        Assert.Equal(InboxMessageStatus.PROCESSED, Assert.Single(_store.Inbox).Status);
    }
}
