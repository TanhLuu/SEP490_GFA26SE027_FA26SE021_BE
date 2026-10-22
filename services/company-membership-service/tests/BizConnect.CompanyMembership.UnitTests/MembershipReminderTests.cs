using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipReminderTests
{
    [Fact]
    public async Task Default_schedule_can_be_changed_and_disabled_with_version_checks()
    {
        var tenant = Guid.NewGuid(); var store = new MembershipBenefitTests.Store(); var actor = new Actor(tenant);
        var service = new MembershipReminderService(store, actor, TimeProvider.System, new MembershipBenefitTests.ActiveTenant());
        var initial = await service.GetAsync(tenant, default);
        Assert.True(initial.IsDefault); Assert.Equal(new[] { 7, 1 }, initial.DaysBefore); Assert.Empty(store.Rows);
        var saved = await service.SaveAsync(tenant, new([1, 30, 7], 0), default);
        Assert.Equal(new[] { 30, 7, 1 }, saved.DaysBefore); Assert.Equal(1, saved.Version);
        Assert.Equal(actor.AccountId, Assert.Single(store.Rows.OfType<MembershipReminderPolicy>()).UpdatedByAccountId);
        var conflict = await Assert.ThrowsAsync<BusinessException>(() => service.SaveAsync(tenant, new([1], 0), default));
        Assert.Equal(409, conflict.Status);
        var disabled = await service.SaveAsync(tenant, new([], saved.Version), default);
        Assert.Empty(disabled.DaysBefore); Assert.False(disabled.IsDefault); Assert.Equal(2, disabled.Version);
    }
    [Fact]
    public async Task Wrong_association_and_invalid_schedules_do_not_write()
    {
        var tenant = Guid.NewGuid(); var store = new MembershipBenefitTests.Store();
        var service = new MembershipReminderService(store, new Actor(tenant), TimeProvider.System, new MembershipBenefitTests.ActiveTenant());
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.GetAsync(Guid.NewGuid(), default))).Status);
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.SaveAsync(Guid.NewGuid(), new([7], 0), default))).Status);
        foreach (var days in new int[]?[] { null, [0], [61], [7, 7], [1, 2, 3, 4, 5, 6, 7] })
            Assert.Equal("INVALID_MEMBERSHIP_REMINDER_DAYS", (await Assert.ThrowsAsync<BusinessException>(() => service.SaveAsync(tenant, new(days, 0), default))).Code);
        Assert.Empty(store.Rows);
    }
    [Fact]
    public async Task Suspended_association_cannot_change_the_schedule()
    {
        var tenant = Guid.NewGuid(); var store = new MembershipBenefitTests.Store();
        var service = new MembershipReminderService(store, new Actor(tenant), TimeProvider.System, new MembershipBenefitTests.ActiveTenant { Suspended = tenant });
        Assert.Equal("TENANT_NOT_ACTIVE", (await Assert.ThrowsAsync<BusinessException>(() => service.SaveAsync(tenant, new([7], 0), default))).Code);
        Assert.Empty(store.Rows);
    }
    private sealed class Actor(Guid tenant) : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task AssociationAsync(Guid id, CancellationToken ct) => id == tenant ? Task.CompletedTask : Task.FromException(new BusinessException(403, "FORBIDDEN"));
        public Task ApplicantAsync(CancellationToken ct) => throw new InvalidOperationException();
        public Task OwnerAsync(Guid companyId, CancellationToken ct) => throw new InvalidOperationException();
        public Task SuperAdminAsync(CancellationToken ct) => throw new InvalidOperationException();
    }
}
