using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.CompleteTenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.ProcessVerifiedPayment;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantProvisioning.Commands;

// FN-012-03 Track and complete activation
public sealed class ProvisioningGuardTests
{
    private readonly FakeActivation _store = new();
    private readonly FakeStorageProvisioner _storage = new();
    private readonly FakeSubscriptions _subscriptions = new();
    private readonly TestClock _clock = new();
    private TenantProvisioningActions Actions() => new(_store, _store, _storage, _clock);

    private void Paid()
    {
        _store.Row.StartProvisioning(TestData.Now.AddDays(-1));
        _store.Row.Subscriptions[0].ConfirmVerifiedPayment(Guid.NewGuid(), TestData.Now.AddDays(-1));
    }

    private Task<TenantActivationResult> Complete(Guid? tenant = null) =>
        new CompleteTenantProvisioningCommandHandler(Actions()).Handle(new(tenant ?? TestData.TenantId), default);

    private PlatformSubscriptionPaymentVerified Payment(Guid? invoice = null) =>
        new(Guid.NewGuid(), invoice ?? Guid.NewGuid(), TestData.TenantId, _store.Row.Subscriptions[0].SubscriptionId, TestData.Now, TestData.Now, "verified-bank-reference");

    private Task<VerifiedPaymentPersistenceResult> Process(PlatformSubscriptionPaymentVerified payment) =>
        new ProcessVerifiedPaymentCommandHandler(_store, _store, new(_subscriptions, _subscriptions, _subscriptions, _subscriptions), Actions()).Handle(new(payment, "{}", TestData.Now), default);

    private int Outbox => _store.Added.OfType<OutboxMessage>().Count();

    [Fact, UnitCase("FN-012-03", "UTCID16", "A", Pre = "Paid and PROVISIONING; legal dossier not approved", Input = "Complete provisioning",
        Return = "Tenant stays PROVISIONING; no AA access event", Exception = "ConflictException LEGAL_VERIFICATION_REQUIRED")]
    public async Task FN012_03_UTCID16_LegalDossierMustBeApproved()
    {
        Paid();
        _store.LegalApproved = false;

        var error = await Assert.ThrowsAsync<ConflictException>(() => Complete());

        Assert.Equal("LEGAL_VERIFICATION_REQUIRED", error.Code);
        Assert.Equal(TenantStatus.PROVISIONING, _store.Row.Status);
        Assert.Equal(0, Outbox);
    }

    [Fact, UnitCase("FN-012-03", "UTCID17", "A", Pre = "Paid and PROVISIONING; AA access preparation not finished", Input = "Complete provisioning",
        Return = "Tenant stays PROVISIONING", Exception = "ConflictException (administrator access preparation has not completed)")]
    public async Task FN012_03_UTCID17_AdministratorPreparationMustBeComplete()
    {
        Paid();
        _store.PreparationComplete = false;

        await Assert.ThrowsAsync<ConflictException>(() => Complete());

        Assert.Equal(TenantStatus.PROVISIONING, _store.Row.Status);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-012-03", "UTCID18", "A", Pre = "Tenant still PENDING (initial plan not paid)", Input = "Complete provisioning",
        Return = "Tenant stays PENDING", Exception = "ConflictException (provisioning cannot be completed)")]
    public async Task FN012_03_UTCID18_UnpaidTenantCannotBeActivated()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Complete());

        Assert.Equal(TenantStatus.PENDING, _store.Row.Status);
        Assert.Equal(0, Outbox);
    }

    [Fact, UnitCase("FN-012-03", "UTCID19", "A", Pre = "PROVISIONING but the initial term has no verified invoice", Input = "Complete provisioning",
        Return = "Tenant stays PROVISIONING", Exception = "ConflictException (a verified pending subscription is required)")]
    public async Task FN012_03_UTCID19_VerifiedInvoiceIsRequired()
    {
        _store.Row.StartProvisioning(TestData.Now.AddDays(-1));

        await Assert.ThrowsAsync<ConflictException>(() => Complete());

        Assert.Equal(TenantStatus.PROVISIONING, _store.Row.Status);
    }

    [Fact, UnitCase("FN-012-03", "UTCID20", "A", Pre = "Paid and PROVISIONING; a service cannot create the association schema", Input = "Complete provisioning",
        Return = "Tenant stays PROVISIONING for the worker to retry; nothing saved", Exception = "InvalidOperationException from storage")]
    public async Task FN012_03_UTCID20_StorageFailureLeavesTenantProvisioning()
    {
        Paid();
        _storage.Failure = new InvalidOperationException("schema t_x not ready");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Complete());

        Assert.Equal(TenantStatus.PROVISIONING, _store.Row.Status);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-012-03", "UTCID21", "A", Pre = "No tenant with this id", Input = "Complete provisioning of an unknown tenant",
        Return = "Nothing saved", Exception = "NotFoundException")]
    public async Task FN012_03_UTCID21_UnknownTenantIsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Complete(Guid.NewGuid()));
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-012-03", "UTCID22", "A", Pre = "Paid and PROVISIONING; appointed AA cannot be resolved", Input = "Complete provisioning",
        Return = "Tenant stays PROVISIONING; no AA access event", Exception = "ConflictException (administrator candidate could not be resolved)")]
    public async Task FN012_03_UTCID22_AdministratorMustBeResolved()
    {
        Paid();
        _store.Administrator = null;

        await Assert.ThrowsAsync<ConflictException>(() => Complete());

        Assert.Equal(TenantStatus.PROVISIONING, _store.Row.Status);
        Assert.Equal(0, Outbox);
    }

    [Fact, UnitCase("FN-012-03", "UTCID23", "A", Pre = "Tenant already PROVISIONING with a verified invoice", Input = "Verified payment for a different invoice",
        Return = "Original invoice kept", Exception = "ConflictException (cannot accept a newly associated invoice)")]
    public async Task FN012_03_UTCID23_ProvisioningTenantRejectsSecondInvoice()
    {
        var first = Payment();
        await Process(first);

        await Assert.ThrowsAsync<ConflictException>(() => Process(Payment()));

        Assert.Equal(first.InvoiceId, _store.Row.Subscriptions[0].BillingInvoiceId);
    }

    [Fact, UnitCase("FN-012-03", "UTCID24", "A", Pre = "Association SUSPENDED with an unpaid initial term", Input = "Verified payment",
        Return = "Tenant stays SUSPENDED", Exception = "ConflictException (cannot be applied while Tenant status is SUSPENDED)")]
    public async Task FN012_03_UTCID24_PaymentNotAppliedToSuspendedTenant()
    {
        _store.Row.Status = TenantStatus.SUSPENDED;

        await Assert.ThrowsAsync<ConflictException>(() => Process(Payment()));

        Assert.Equal(TenantStatus.SUSPENDED, _store.Row.Status);
    }

    [Fact, UnitCase("FN-012-03", "UTCID25", "A", Pre = "Payment event already processed with payload {}", Input = "Same event id with another payload",
        Return = "No second processing", Exception = "ConflictException (EventId already used with a different payload)")]
    public async Task FN012_03_UTCID25_ReusedEventIdWithOtherPayloadIsRejected()
    {
        var payment = Payment();
        await Process(payment);
        var saves = _store.Saves;

        await Assert.ThrowsAsync<ConflictException>(() =>
            new ProcessVerifiedPaymentCommandHandler(_store, _store, new(_subscriptions, _subscriptions, _subscriptions, _subscriptions), Actions()).Handle(new(payment, "{\"amount\":1}", TestData.Now), default));

        Assert.Single(_store.Inbox);
        Assert.Equal(saves, _store.Saves);
    }

    [Fact, UnitCase("FN-012-03", "UTCID14", "N", Pre = "Paid and PROVISIONING; schema ready", Input = "Complete provisioning",
        Return = "Initial term ACTIVE from the activation time; tenant ACTIVE", Exception = "None")]
    public async Task FN012_03_UTCID14_ActivationStartsInitialTerm()
    {
        Paid();

        await Complete();

        var term = _store.Row.Subscriptions[0];
        Assert.Equal((TenantStatus.ACTIVE, TenantSubscriptionStatus.ACTIVE), (_store.Row.Status, term.Status));
        Assert.Equal(TestData.Now, term.StartsAt);
        Assert.True(term.EndsAt > term.StartsAt);
    }
}
