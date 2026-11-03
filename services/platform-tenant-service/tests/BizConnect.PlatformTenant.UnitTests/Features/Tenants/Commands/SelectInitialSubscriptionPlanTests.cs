using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.Tenants.Commands.SelectInitialSubscriptionPlan;

namespace BizConnect.PlatformTenant.UnitTests.Features.Tenants.Commands;

// FN-012-02 Choose the initial plan
public sealed class SelectInitialSubscriptionPlanTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly TestAccount _actor = new();

    private Task<Guid> Select() =>
        new SelectInitialSubscriptionPlanCommandHandler(_store, _actor, new TestClock()).Handle(new(_store.Registration!.AssociationRegistrationId, _store.Version!.PlanVersionId), default);

    [Fact, UnitCase("FN-012-02", "UTCID01", "N", Pre = "Assigned administrator; pending tenant; approved legal dossier", Input = "Selectable yearly plan; then replay the same request",
        Return = "One initial term and invoice event; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN012_02_UTCID01_SelectsInitialPlanAndReplaysWithoutSecondInvoice()
    {
        var id = await Select();

        Assert.Equal(id, Assert.Single(_store.Tenant!.Subscriptions).SubscriptionId);
        Assert.Equal(_store.Version!.PlanVersionId, _store.Registration!.RequestedPlanVersionId);
        Assert.Equal(SubscriptionInvoiceRequest.EventType, Assert.Single(_store.Added.OfType<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
        Assert.Equal(id, await Select());
        Assert.Single(_store.Tenant.Subscriptions);
        Assert.Single(_store.Added.OfType<OutboxMessage>());
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-012-02", "UTCID02", "A", Pre = "Registration belongs to another account", Input = "Initial plan selection",
        Return = "No subscription or event", Exception = "NotFoundException")]
    public async Task FN012_02_UTCID02_AnotherAccountCannotSelect()
    {
        _actor.AccountId = Guid.NewGuid();

        await Assert.ThrowsAsync<NotFoundException>(() => Select());
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-012-02", "UTCID03", "A", Pre = "Legal dossier not approved", Input = "Initial plan selection",
        Return = "No subscription or invoice", Exception = "ConflictException")]
    public async Task FN012_02_UTCID03_UnapprovedLegalDossierBlocksPurchase()
    {
        _store.LegalApproved = false;

        var error = await Assert.ThrowsAsync<ConflictException>(() => Select());

        Assert.Equal("LEGAL_VERIFICATION_REQUIRED", error.Code);
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-012-02", "UTCID04", "A", Pre = "Tenant already ACTIVE", Input = "Initial plan selection",
        Return = "Nothing saved", Exception = "ConflictException")]
    public async Task FN012_02_UTCID04_OperatingTenantCannotBuyInitialTerm()
    {
        _store.Tenant = TestData.Tenant();

        await Assert.ThrowsAsync<ConflictException>(() => Select());
        Assert.Empty(_store.Added);
    }
}
