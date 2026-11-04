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

    [Fact, UnitCase("FN-030-04", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_04_UTCID04_ReturnsDefaultsWithoutCreatingPolicy()
    {
        var result = await new ReminderGetQueryHandler(Actions(), _store, _actor).Handle(new(TestData.TenantId), default);

        Assert.Equal(new[] { 7, 1 }, result.DaysBefore);
        Assert.True(result.IsDefault);
        Assert.Equal(0, result.Version);
        Assert.Empty(_store.Added);
    }
}
