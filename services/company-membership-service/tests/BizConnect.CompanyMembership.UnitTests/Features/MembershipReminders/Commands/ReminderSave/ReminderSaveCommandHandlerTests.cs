using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipReminders.Commands.ReminderSave;

public sealed class ReminderSaveCommandHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeTenantValidation _tenants=new();
    private MembershipReminderActions Actions() => new(_store,_actor,_clock,_tenants);

    private Task<MembershipReminderView> Save(long version = 0, int[]? days = null) =>
        new ReminderSaveCommandHandler(_store, _actor, _clock, _tenants).Handle(new(TestData.TenantId, new(days ?? [1, 7], version)), default);

    [Fact]
    public async Task StoresCanonicalDescendingThresholds()
    {
        var result = await Save();

        Assert.Equal(new[] { 7, 1 }, result.DaysBefore);
        Assert.Equal((1L, false), (result.Version, result.IsDefault));
        Assert.Equal(TestData.AccountId, Assert.Single(_store.Rows<MembershipReminderPolicy>()).UpdatedByAccountId);
        Assert.Equal(1, _store.Saves);
    }

    [Fact]
    public async Task StalePolicyCannotOverwriteThresholds()
    {
        await Save();

        await Expect.Failure(() => Save(days: [14]), "CONCURRENCY_CONFLICT");
        Assert.Equal(new[] { 7, 1 }, _store.Rows<MembershipReminderPolicy>().Single().DaysBefore);
        Assert.Equal(1, _store.Saves);
    }
}
