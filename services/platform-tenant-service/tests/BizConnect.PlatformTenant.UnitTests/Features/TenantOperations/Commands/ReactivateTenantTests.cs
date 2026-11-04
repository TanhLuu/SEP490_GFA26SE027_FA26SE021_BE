using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ReactivateTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Commands;

// FN-013-02 Suspend, restore or reactivate
public sealed class ReactivateTenantTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    public ReactivateTenantTests() => _store.Row = TestData.Tenant(TenantStatus.CLOSED);

    private Task<TenantLifecycleResponse> Execute() =>
        new ReactivateTenantCommandHandler(_store, _store, _actor, _clock).Handle(new(TestData.TenantId), default);

    [Fact, UnitCase("FN-013-02", "UTCID05", "N", Pre = "Tenant is CLOSED", Input = "ReactivateTenant; then replay the same request",
        Return = "State/version advanced and one IAM lifecycle event; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN013_02_UTCID05_AppliesLifecycleAndEmitsAccessEventOnlyOnce()
    {
        var before = _store.Row!.Version;

        var result = await Execute();

        Assert.Equal((TenantStatus.ACTIVE, before + 1, false), (result.Status, result.Version, result.WasAlreadyApplied));
        Assert.Equal(IntegrationEventTypes.AssociationAdminAccessActivationRequested, Assert.Single(_store.Added.OfType<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
        var version = _store.Row!.Version;

        Assert.True((await Execute()).WasAlreadyApplied);
        Assert.Equal(version, _store.Row.Version);
        Assert.Single(_store.Added.OfType<OutboxMessage>());
    }

    [Fact, UnitCase("FN-013-02", "UTCID06", "A", Pre = "Tenant is PENDING", Input = "ReactivateTenant",
        Return = "No write or event", Exception = "ConflictException")]
    public async Task FN013_02_UTCID06_RejectsInvalidSourceState()
    {
        _store.Row = TestData.Tenant(TenantStatus.PENDING);

        await Assert.ThrowsAsync<ConflictException>(() => Execute());
        Assert.Equal(0, _store.Saves);
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-013-02", "UTCID11", "B", Pre = "Tenant already ACTIVE", Input = "ReactivateTenant", Return = "Reported as already applied; no version change or event", Exception = "None")]
    public async Task FN013_02_UTCID11_ActiveTenantIsAlreadyReactivated()
    {
        _store.Row = TestData.Tenant(TenantStatus.ACTIVE);
        var version = _store.Row.Version;

        Assert.True((await Execute()).WasAlreadyApplied);
        Assert.Equal(version, _store.Row.Version);
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-013-02", "UTCID12", "A", Pre = "Signed-in principal has no account id", Input = "ReactivateTenant", Return = "No write or event", Exception = "ForbiddenException")]
    public async Task FN013_02_UTCID12_AccountIsRequired()
    {
        _actor.AccountId = null;

        await Assert.ThrowsAsync<ForbiddenException>(() => Execute());
        Assert.Equal(0, _store.Saves);
    }
}
