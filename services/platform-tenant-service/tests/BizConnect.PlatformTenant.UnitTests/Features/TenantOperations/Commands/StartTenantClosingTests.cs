using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.StartTenantClosing;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Commands;

// FN-013-03 Start closing and close an association
public sealed class StartTenantClosingTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    public StartTenantClosingTests() => _store.Row = TestData.Tenant(TenantStatus.ACTIVE);

    private Task<TenantLifecycleResponse> Execute() =>
        new StartTenantClosingCommandHandler(_store, _store, _actor, _clock).Handle(new(TestData.TenantId), default);

    [Fact, UnitCase("FN-013-03", "UTCID02", "N", Pre = "Tenant is ACTIVE", Input = "StartTenantClosing; then replay the same request",
        Return = "State/version advanced and one IAM lifecycle event; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN013_03_UTCID02_AppliesLifecycleAndEmitsAccessEventOnlyOnce()
    {
        var before = _store.Row!.Version;

        var result = await Execute();

        Assert.Equal((TenantStatus.CLOSING, before + 1, false), (result.Status, result.Version, result.WasAlreadyApplied));
        Assert.Equal(IntegrationEventTypes.AssociationAdminAccessRevocationRequested, Assert.Single(_store.Added.OfType<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
        var version = _store.Row!.Version;

        Assert.True((await Execute()).WasAlreadyApplied);
        Assert.Equal(version, _store.Row.Version);
        Assert.Single(_store.Added.OfType<OutboxMessage>());
    }

    [Fact, UnitCase("FN-013-03", "UTCID05", "A", Pre = "Tenant is PENDING", Input = "StartTenantClosing",
        Return = "No write or event", Exception = "ConflictException")]
    public async Task FN013_03_UTCID05_RejectsInvalidSourceState()
    {
        _store.Row = TestData.Tenant(TenantStatus.PENDING);

        await Assert.ThrowsAsync<ConflictException>(() => Execute());
        Assert.Equal(0, _store.Saves);
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-013-03", "UTCID08", "A", Pre = "Tenant is SUSPENDED", Input = "StartTenantClosing", Return = "No write or event", Exception = "ConflictException")]
    public async Task FN013_03_UTCID08_OnlyActiveTenantStartsClosing()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);

        await Assert.ThrowsAsync<ConflictException>(() => Execute());
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-013-03", "UTCID12", "B", Pre = "Tenant already CLOSING", Input = "StartTenantClosing", Return = "Reported as already applied; no event", Exception = "None")]
    public async Task FN013_03_UTCID12_ClosingTenantIsAlreadyClosing()
    {
        _store.Row = TestData.Tenant(TenantStatus.CLOSING);

        Assert.True((await Execute()).WasAlreadyApplied);
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-013-03", "UTCID09", "A", Pre = "Signed-in principal has no account id", Input = "StartTenantClosing", Return = "No write or event", Exception = "ForbiddenException")]
    public async Task FN013_03_UTCID09_AccountIsRequired()
    {
        _actor.AccountId = null;

        await Assert.ThrowsAsync<ForbiddenException>(() => Execute());
        Assert.Equal(0, _store.Saves);
    }
}
