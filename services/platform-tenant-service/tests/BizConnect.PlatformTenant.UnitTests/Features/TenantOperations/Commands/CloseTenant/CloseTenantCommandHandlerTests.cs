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

public sealed class CloseTenantCommandHandlerTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    public CloseTenantCommandHandlerTests() => _store.Row = TestData.Tenant(TenantStatus.ACTIVE);

    private Task<TenantLifecycleResponse> Close() =>
        new CloseTenantCommandHandler(_store, _store, _actor, _clock).Handle(new(TestData.TenantId), default);

    [Fact]
    public async Task AppliesLifecycleAndEmitsAccessEventOnlyOnce()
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

    [Fact]
    public async Task RejectsInvalidSourceState()
    {
        _store.Row = TestData.Tenant(TenantStatus.PENDING);

        await Assert.ThrowsAsync<ConflictException>(() => Close());
        Assert.Equal(0, _store.Saves);
        Assert.Empty(_store.Added);
    }

    [Fact]
    public async Task SuspendedTenantClosesDirectly()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);

        var result = await Close();

        Assert.Equal(TenantStatus.CLOSED, result.Status);
        Assert.Equal(TestData.Now, _store.Row.ClosedAt);
        Assert.Equal(IntegrationEventTypes.AssociationAdminAccessRevocationRequested, Assert.Single(_store.Added.OfType<OutboxMessage>()).EventType);
    }

    [Fact]
    public async Task LegacyClosingTenantCanStillBeClosed()
    {
        _store.Row = TestData.Tenant(TenantStatus.CLOSING);

        Assert.Equal(TenantStatus.CLOSED, (await Close()).Status);
    }

    [Fact]
    public async Task ClosedTenantIsAlreadyClosed()
    {
        _store.Row = TestData.Tenant(TenantStatus.CLOSED);

        Assert.True((await Close()).WasAlreadyApplied);
        Assert.Empty(_store.Added);
    }

    [Fact]
    public async Task UnknownTenant()
    {
        _store.Row = null;

        await Assert.ThrowsAsync<NotFoundException>(() => Close());
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task PrincipalWithoutAccountCannotClose()
    {
        _actor.AccountId = null;

        await Assert.ThrowsAsync<ForbiddenException>(() => Close());
        Assert.Equal(TenantStatus.ACTIVE, _store.Row!.Status);
        Assert.Empty(_store.Added.OfType<OutboxMessage>());
    }

    [Fact]
    public async Task RecordsWhoClosedAndWhen()
    {
        await Close();

        var history = _store.Row!.StatusHistory.Last();
        Assert.Equal((TenantStatus.ACTIVE, TenantStatus.CLOSED, _actor.AccountId, TestData.Now), (history.FromStatus, history.ToStatus, history.ChangedByAccountId, history.ChangedAt));
    }

    [Fact]
    public async Task NoOwnerClosesWithoutAccessEvent()
    {
        _store.Owner = null;

        Assert.Equal(TenantStatus.CLOSED, (await Close()).Status);
        Assert.Empty(_store.Added.OfType<OutboxMessage>());
    }

    [Fact]
    public void EmptyActorIsRejectedByTheRule()
    {
        var tenant = TestData.Tenant(TenantStatus.ACTIVE);

        Assert.Throws<DomainValidationException>(() => tenant.Close(Guid.Empty, TestData.Now));
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
    }
}
