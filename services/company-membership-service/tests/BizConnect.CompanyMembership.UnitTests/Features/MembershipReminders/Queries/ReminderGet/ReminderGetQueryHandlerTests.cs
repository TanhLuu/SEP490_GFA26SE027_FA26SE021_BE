using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipReminders.Queries.ReminderGet;

public sealed class ReminderGetQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeTenantValidation _tenants=new();
    private MembershipReminderActions Actions() => new(_store,_actor,_clock,_tenants);

    [Fact]
    public async Task ReturnsDefaultsWithoutCreatingPolicy()
    {
        var result = await new ReminderGetQueryHandler(_store, _actor).Handle(new(TestData.TenantId), default);

        Assert.Equal(new[] { 7, 1 }, result.DaysBefore);
        Assert.True(result.IsDefault);
        Assert.Equal(0, result.Version);
        Assert.Empty(_store.Added);
    }
}
