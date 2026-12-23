using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ReactivateTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Commands.ReactivateTenant;

/// <summary>
/// Reactivation must emit the access change only once.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ReactivateTenantCommandHandlerTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    public ReactivateTenantCommandHandlerTests() => _store.Row = TestData.Tenant(TenantStatus.CLOSED);

    private long _version = TestData.Tenant(TenantStatus.CLOSED).Version;

    private Task<TenantLifecycleResponse> Execute() =>
        new ReactivateTenantCommandHandler(_store, _store, _actor, _clock, new FakeLifecycleFacts()).Handle(new(TestData.TenantId, new() { Version = _version, Reason = "Association returns" }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task AppliesLifecycleAndEmitsAccessEventOnlyOnce()
    {
        var before = _store.Row!.Version;

        var result = await Execute();

        Assert.Equal((TenantStatus.SUSPENDED, before + 1, false), (result.Status, result.Version, result.WasAlreadyApplied));
        Assert.Equal(IntegrationEventTypes.AssociationAdminAccessActivationRequested, Assert.Single(_store.Added.OfType<OutboxMessage>(), m => m.EventType != "platform.tenant.status_changed.v1").EventType);
        Assert.Equal(1, _store.Saves);
        var version = _store.Row!.Version;

        // A repeated click carries the version before the change and is refused.
        await Assert.ThrowsAsync<ConflictException>(Execute);
        Assert.Equal(version, _store.Row.Version);
        Assert.Equal(2, _store.Added.OfType<OutboxMessage>().Count());
    }
}
