using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.Tenants.Commands.SelectInitialSubscriptionPlan;

namespace BizConnect.PlatformTenant.UnitTests.Features.Tenants.Commands.SelectInitialSubscriptionPlan;

/// <summary>
/// Limit selection to the assigned account and prevent a second invoice on replay.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SelectInitialSubscriptionPlanCommandHandlerTests
{
    private readonly FakeOnboardingStore _store = new();
    private readonly TestAccount _actor = new();

    private Task<Guid> Select() =>
        new SelectInitialSubscriptionPlanCommandHandler(_store, _actor, new TestClock()).Handle(new(_store.Registration!.AssociationRegistrationId, _store.Version!.PlanVersionId), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task SelectsInitialPlanAndReplaysWithoutSecondInvoice()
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

    [Trait("Type", "A")]
    [Fact]
    public async Task AnotherAccountCannotSelect()
    {
        _actor.AccountId = Guid.NewGuid();

        await Assert.ThrowsAsync<NotFoundException>(() => Select());
        Assert.Empty(_store.Added);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OperatingTenantCannotBuyInitialTerm()
    {
        _store.Tenant = TestData.Tenant();

        await Assert.ThrowsAsync<ConflictException>(() => Select());
        Assert.Empty(_store.Added);
    }
}
