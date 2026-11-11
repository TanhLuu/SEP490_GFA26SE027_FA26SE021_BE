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

    [Fact, UnitCase("FN-030-04", "UTCID01", "N", Pre = "AA manages the renewal reminder policy", Input = "Save reminders at 1 and 7 days before expiry",
        Return = "Stored as [7, 1], version 1, not default; editor recorded", Exception = "None")]
    public async Task FN030_04_UTCID01_StoresCanonicalDescendingThresholds()
    {
        var result = await Save();

        Assert.Equal(new[] { 7, 1 }, result.DaysBefore);
        Assert.Equal((1L, false), (result.Version, result.IsDefault));
        Assert.Equal(TestData.AccountId, Assert.Single(_store.Rows<MembershipReminderPolicy>()).UpdatedByAccountId);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-030-04", "UTCID05", "A", Pre = "Policy version 1", Input = "Version 0",
        Return = "Old thresholds retained", Exception = "BusinessException:409")]
    public async Task FN030_04_UTCID05_StalePolicyCannotOverwriteThresholds()
    {
        await Save();

        await Expect.Failure(() => Save(days: [14]), "CONCURRENCY_CONFLICT");
        Assert.Equal(new[] { 7, 1 }, _store.Rows<MembershipReminderPolicy>().Single().DaysBefore);
        Assert.Equal(1, _store.Saves);
    }
}
