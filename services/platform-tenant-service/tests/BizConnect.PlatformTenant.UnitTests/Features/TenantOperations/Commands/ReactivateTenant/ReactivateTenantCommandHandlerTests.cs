using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ReactivateTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Commands.ReactivateTenant;

public sealed class ReactivateTenantCommandHandlerTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    public ReactivateTenantCommandHandlerTests() => _store.Row = TestData.Tenant(TenantStatus.CLOSED);

    private Task<TenantLifecycleResponse> Execute() =>
        new ReactivateTenantCommandHandler(_store, _store, _actor, _clock).Handle(new(TestData.TenantId), default);

    [Fact]
    public async Task AppliesLifecycleAndEmitsAccessEventOnlyOnce()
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

    [Fact]
    public async Task RejectsInvalidSourceState()
    {
        _store.Row = TestData.Tenant(TenantStatus.PENDING);

        await Assert.ThrowsAsync<ConflictException>(() => Execute());
        Assert.Equal(0, _store.Saves);
        Assert.Empty(_store.Added);
    }

    [Fact]
    public async Task ActiveTenantIsAlreadyReactivated()
    {
        _store.Row = TestData.Tenant(TenantStatus.ACTIVE);
        var version = _store.Row.Version;

        Assert.True((await Execute()).WasAlreadyApplied);
        Assert.Equal(version, _store.Row.Version);
        Assert.Empty(_store.Added);
    }

    [Fact]
    public async Task AccountIsRequired()
    {
        _actor.AccountId = null;

        await Assert.ThrowsAsync<ForbiddenException>(() => Execute());
        Assert.Equal(0, _store.Saves);
    }
}
