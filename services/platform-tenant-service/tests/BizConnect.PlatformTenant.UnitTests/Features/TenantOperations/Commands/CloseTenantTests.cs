using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CloseTenant;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Commands;

// FN-013-03 Close an association (one step)
public sealed class CloseTenantTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();
    public CloseTenantTests() => _store.Row = TestData.Tenant(TenantStatus.ACTIVE);

    private Task<TenantLifecycleResponse> Close() =>
        new CloseTenantCommandHandler(_store, _store, _actor, _clock).Handle(new(TestData.TenantId), default);

    [Fact, UnitCase("FN-013-03", "UTCID01", "N", Pre = "Tenant is ACTIVE", Input = "CloseTenant; then replay the same request",
        Return = "State/version advanced and one IAM lifecycle event; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN013_03_UTCID01_AppliesLifecycleAndEmitsAccessEventOnlyOnce()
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

    [Fact, UnitCase("FN-013-03", "UTCID04", "A", Pre = "Tenant is PENDING", Input = "CloseTenant",
        Return = "No write or event", Exception = "ConflictException")]
    public async Task FN013_03_UTCID04_RejectsInvalidSourceState()
    {
        _store.Row = TestData.Tenant(TenantStatus.PENDING);

        await Assert.ThrowsAsync<ConflictException>(() => Close());
        Assert.Equal(0, _store.Saves);
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-013-03", "UTCID06", "N", Pre = "Tenant is SUSPENDED", Input = "CloseTenant", Return = "CLOSED with closing time; one IAM revocation event", Exception = "None")]
    public async Task FN013_03_UTCID06_SuspendedTenantClosesDirectly()
    {
        _store.Row = TestData.Tenant(TenantStatus.SUSPENDED);

        var result = await Close();

        Assert.Equal(TenantStatus.CLOSED, result.Status);
        Assert.Equal(TestData.Now, _store.Row.ClosedAt);
        Assert.Equal(IntegrationEventTypes.AssociationAdminAccessRevocationRequested, Assert.Single(_store.Added.OfType<OutboxMessage>()).EventType);
    }

    [Fact, UnitCase("FN-013-03", "UTCID08", "N", Pre = "Tenant is CLOSING (left by the former two-step flow)", Input = "CloseTenant", Return = "CLOSED", Exception = "None")]
    public async Task FN013_03_UTCID08_LegacyClosingTenantCanStillBeClosed()
    {
        _store.Row = TestData.Tenant(TenantStatus.CLOSING);

        Assert.Equal(TenantStatus.CLOSED, (await Close()).Status);
    }

    [Fact, UnitCase("FN-013-03", "UTCID11", "B", Pre = "Tenant already CLOSED", Input = "CloseTenant", Return = "Reported as already applied; no event", Exception = "None")]
    public async Task FN013_03_UTCID11_ClosedTenantIsAlreadyClosed()
    {
        _store.Row = TestData.Tenant(TenantStatus.CLOSED);

        Assert.True((await Close()).WasAlreadyApplied);
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-013-03", "UTCID07", "A", Pre = "Tenant id unknown", Input = "CloseTenant", Return = "No write or event", Exception = "NotFoundException")]
    public async Task FN013_03_UTCID07_UnknownTenant()
    {
        _store.Row = null;

        await Assert.ThrowsAsync<NotFoundException>(() => Close());
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-013-03", "UTCID10", "A", Pre = "Tenant is ACTIVE; signed-in principal has no account id", Input = "CloseTenant",
        Return = "Tenant stays ACTIVE; no access event", Exception = "ForbiddenException (principal has no valid account ID)")]
    public async Task FN013_03_UTCID10_PrincipalWithoutAccountCannotClose()
    {
        _actor.AccountId = null;

        await Assert.ThrowsAsync<ForbiddenException>(() => Close());
        Assert.Equal(TenantStatus.ACTIVE, _store.Row!.Status);
        Assert.Empty(_store.Added.OfType<OutboxMessage>());
    }

    [Fact, UnitCase("FN-013-03", "UTCID02", "N", Pre = "Tenant is ACTIVE", Input = "CloseTenant by the signed-in SA",
        Return = "History ACTIVE → CLOSED with the SA account and the closing time", Exception = "None")]
    public async Task FN013_03_UTCID02_RecordsWhoClosedAndWhen()
    {
        await Close();

        var history = _store.Row!.StatusHistory.Last();
        Assert.Equal((TenantStatus.ACTIVE, TenantStatus.CLOSED, _actor.AccountId, TestData.Now), (history.FromStatus, history.ToStatus, history.ChangedByAccountId, history.ChangedAt));
    }

    [Fact, UnitCase("FN-013-03", "UTCID05", "B", Pre = "Tenant is ACTIVE; no association administrator recorded", Input = "CloseTenant",
        Return = "CLOSED without an IAM access event", Exception = "None")]
    public async Task FN013_03_UTCID05_NoOwnerClosesWithoutAccessEvent()
    {
        _store.Owner = null;

        Assert.Equal(TenantStatus.CLOSED, (await Close()).Status);
        Assert.Empty(_store.Added.OfType<OutboxMessage>());
    }

    [Fact, UnitCase("FN-013-03", "UTCID09", "A", Pre = "Tenant is ACTIVE", Input = "Domain rule Close with an empty account id",
        Return = "Tenant stays ACTIVE", Exception = "DomainValidationException")]
    public void FN013_03_UTCID09_EmptyActorIsRejectedByTheRule()
    {
        var tenant = TestData.Tenant(TenantStatus.ACTIVE);

        Assert.Throws<DomainValidationException>(() => tenant.Close(Guid.Empty, TestData.Now));
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
    }
}
