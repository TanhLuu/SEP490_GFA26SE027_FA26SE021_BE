using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CloseTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Commands;

// FN-013-03 Start closing and close an association
public sealed class CloseTenantTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    public CloseTenantTests() => _store.Row = TestData.Tenant(TenantStatus.CLOSING);

    private Task<TenantLifecycleResponse> Close() =>
        new CloseTenantCommandHandler(_store, _store, _actor, _clock).Handle(new(TestData.TenantId), default);

    [Fact, UnitCase("FN-013-03", "UTCID02", "N", Pre = "Tenant is CLOSING", Input = "CloseTenant; then replay the same request",
        Return = "State/version advanced and one IAM lifecycle event; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN013_03_UTCID02_AppliesLifecycleAndEmitsAccessEventOnlyOnce()
    {
        var before = _store.Row!.Version;

        var result = await Close();

        Assert.Equal((TenantStatus.CLOSED, before + 1, false), (result.Status, result.Version, result.WasAlreadyApplied));
        Assert.Equal(IntegrationEventTypes.AssociationAdminAccessRevocationRequested, Assert.Single(_store.Added.OfType<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
        var version = _store.Row!.Version;

        Assert.True((await Close()).WasAlreadyApplied);
        Assert.Equal(version, _store.Row.Version);
        Assert.Single(_store.Added.OfType<OutboxMessage>());
    }

    [Fact, UnitCase("FN-013-03", "UTCID03", "A", Pre = "Tenant is PENDING", Input = "CloseTenant",
        Return = "No write or event", Exception = "ConflictException")]
    public async Task FN013_03_UTCID03_RejectsInvalidSourceState()
    {
        _store.Row = TestData.Tenant(TenantStatus.PENDING);

        await Assert.ThrowsAsync<ConflictException>(() => Close());
        Assert.Equal(0, _store.Saves);
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-013-03", "UTCID06", "A", Pre = "Tenant is SUSPENDED (closing not started)", Input = "CloseTenant", Return = "No write or event", Exception = "ConflictException")]
    public async Task FN013_03_UTCID06_ClosingMustStartFirst()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);

        await Assert.ThrowsAsync<ConflictException>(() => Close());
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-013-03", "UTCID07", "B", Pre = "Tenant already CLOSED", Input = "CloseTenant", Return = "Reported as already applied; no event", Exception = "None")]
    public async Task FN013_03_UTCID07_ClosedTenantIsAlreadyClosed()
    {
        _store.Row = TestData.Tenant(TenantStatus.CLOSED);

        Assert.True((await Close()).WasAlreadyApplied);
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-013-03", "UTCID08", "A", Pre = "Tenant id unknown", Input = "CloseTenant", Return = "No write or event", Exception = "NotFoundException")]
    public async Task FN013_03_UTCID08_UnknownTenant()
    {
        _store.Row = null;

        await Assert.ThrowsAsync<NotFoundException>(() => Close());
        Assert.Equal(0, _store.Saves);
    }
}
