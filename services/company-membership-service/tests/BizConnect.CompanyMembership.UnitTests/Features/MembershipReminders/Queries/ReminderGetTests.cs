using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipReminders.Queries;

// FN-030-04 Configure renewal reminder policy
public sealed class ReminderGetTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeTenantValidation _tenants=new();
    private MembershipReminderActions Actions() => new(_store,_actor,_clock,_tenants);

    [Fact, UnitCase("FN-030-04", "UTCID02", "N", Pre = "No reminder policy saved", Input = "AA reads the policy",
        Return = "Default [7, 1] returned (IsDefault, version 0); nothing created", Exception = "None")]
    public async Task FN030_04_UTCID02_ReturnsDefaultsWithoutCreatingPolicy()
    {
        var result = await new ReminderGetQueryHandler(Actions(), _store, _actor).Handle(new(TestData.TenantId), default);

        Assert.Equal(new[] { 7, 1 }, result.DaysBefore);
        Assert.True(result.IsDefault);
        Assert.Equal(0, result.Version);
        Assert.Empty(_store.Added);
    }
}
