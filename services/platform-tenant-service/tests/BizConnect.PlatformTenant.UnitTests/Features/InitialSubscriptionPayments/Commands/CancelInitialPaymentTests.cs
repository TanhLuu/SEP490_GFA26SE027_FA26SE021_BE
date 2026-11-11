using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.CancelInitialPayment;

namespace BizConnect.PlatformTenant.UnitTests.Features.InitialSubscriptionPayments.Commands;

// FN-012-03 Track and complete activation
public sealed class CancelInitialPaymentTests
{
    private readonly FakeOnboardingStore _onboarding = new();
    private readonly FakeSubscriptions _store;
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    public CancelInitialPaymentTests()
    {
        var term = TestData.Term(_onboarding.Tenant!, _onboarding.Version, paid: false);
        _onboarding.Registration!.SelectInitialPlan(term.PlanVersionId, TestData.AccountId, TestData.Now);
        _store = new() { Row = _onboarding.Tenant, Registration = _onboarding.Registration! };
        _store.Outbox.Add(SubscriptionInvoiceRequest.Create(term, term.PlanVersion, TestData.Now));
    }

    private Task<bool> Cancel() =>
        new CancelInitialPaymentCommandHandler(_onboarding, _actor, _clock, new TenantSubscriptionsActions(_store, _store, _store, _store, _store, new FakeAiAdministration())).Handle(new(_onboarding.Registration!.AssociationRegistrationId, _store.Row!.Subscriptions[0].SubscriptionId), default);

    [Fact, UnitCase("FN-012-03", "UTCID04", "N", Pre = "Assigned owner; pending tenant; unpaid initial plan", Input = "Cancel initial purchase",
        Return = "Term cancelled and initial selection cleared", Exception = "None")]
    public async Task FN012_03_UTCID04_CancelsInitialTermAndReleasesSelectedPlan()
    {
        Assert.True(await Cancel());
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, _store.Row!.Subscriptions[0].Status);
        Assert.Null(_store.Registration.RequestedPlanVersionId);
        Assert.Single(_store.CancelledInvoices);
    }
}
