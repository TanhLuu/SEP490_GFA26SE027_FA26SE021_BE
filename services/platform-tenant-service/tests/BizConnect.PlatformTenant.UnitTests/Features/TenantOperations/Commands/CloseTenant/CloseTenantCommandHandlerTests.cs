using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CloseTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Commands.CloseTenant;

/// <summary>
/// Closing an association must emit the access change only once.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CloseTenantCommandHandlerTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    public CloseTenantCommandHandlerTests() => _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);

    private long _version = TestData.Tenant(TenantStatus.SUSPENDED).Version;

    private Task<TenantLifecycleResponse> Close() =>
        new CloseTenantCommandHandler(_store, _store, _actor, _clock, new(new FakeLifecycleFacts(), new FakeLifecycleFacts())).Handle(new(TestData.TenantId, new() { Version = _version, Reason = "Association dissolved" }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task AppliesLifecycleAndEmitsAccessEventOnlyOnce()
    {
        var before = _store.Row!.Version;

        var result = await Close();

        Assert.Equal((TenantStatus.CLOSED, before + 1, false), (result.Status, result.Version, result.WasAlreadyApplied));
        Assert.Equal(IntegrationEventTypes.AssociationAdminAccessRevocationRequested, Assert.Single(_store.Added.OfType<OutboxMessage>(), m => m.EventType != "platform.tenant.status_changed.v1").EventType);
        Assert.Equal(1, _store.Saves);
        var version = _store.Row!.Version;

        // A repeated click carries the version before the change and is refused.
        await Assert.ThrowsAsync<ConflictException>(Close);
        Assert.Equal(version, _store.Row.Version);
        Assert.Equal(2, _store.Added.OfType<OutboxMessage>().Count());
    }
}
