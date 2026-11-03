using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipReminders.Commands;

// FN-030-04 Configure renewal reminder policy
public sealed class ReminderSaveTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeTenantValidation _tenants=new();
    private MembershipReminderActions Actions() => new(_store,_actor,_clock,_tenants);

    private Task<MembershipReminderView> Save(long version = 0, int[]? days = null) =>
        new ReminderSaveCommandHandler(Actions(), _store, _actor, _clock, _tenants).Handle(new(TestData.TenantId, new(days ?? [1, 7], version)), default);

    [Fact, UnitCase("FN-030-04", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_04_UTCID01_StoresCanonicalDescendingThresholds()
    {
        var result = await Save();

        Assert.Equal(new[] { 7, 1 }, result.DaysBefore);
        Assert.Equal((1L, false), (result.Version, result.IsDefault));
        Assert.Equal(TestData.AccountId, Assert.Single(_store.Rows<MembershipReminderPolicy>()).UpdatedByAccountId);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-030-04", "UTCID02", "B", Pre = "Valid stored state", Input = "61 days before expiry",
        Return = "No policy saved", Exception = "BusinessException:400")]
    public async Task FN030_04_UTCID02_RejectsDayBeyondSixty()
    {
        await Expect.Failure(() => Save(days: [61]), "INVALID_MEMBERSHIP_REMINDER_DAYS");
        Assert.Empty(_store.Added);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-030-04", "UTCID03", "A", Pre = "Policy version 1", Input = "Version 0",
        Return = "Old thresholds retained", Exception = "BusinessException:409")]
    public async Task FN030_04_UTCID03_StalePolicyCannotOverwriteThresholds()
    {
        await Save();

        await Expect.Failure(() => Save(days: [14]), "CONCURRENCY_CONFLICT");
        Assert.Equal(new[] { 7, 1 }, _store.Rows<MembershipReminderPolicy>().Single().DaysBefore);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-030-04", "UTCID04", "A", Pre = "Caller administers another tenant", Input = "Valid request",
        Return = "No policy write", Exception = "BusinessException:403")]
    public async Task FN030_04_UTCID04_OtherTenantAdministratorCannotSave()
    {
        _actor.Tenant = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<BusinessException>(() => Save());

        Assert.Equal(403, error.Status);
        Assert.Empty(_store.Added);
        Assert.Empty(_tenants.Checked);
    }
}
