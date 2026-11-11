using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceAssociationQuestionLimit;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Queries;

// FN-028-01 Purchase, renew, change package immediately or apply a prepaid term
public sealed class AllowanceAssociationQuestionLimitTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeTenantValidation _tenants=new();
    private readonly FakePlatformQuota _quota=new();
    private MembershipAllowanceActions Actions() => new(_store,_actor,_clock,_tenants,_quota);

    [Fact, UnitCase("FN-028-01", "UTCID08", "N", Pre = "Platform plan allows 100 assistant questions per association", Input = "Read the association question ceiling",
        Return = "100 (read from the platform quota)", Exception = "None")]
    public async Task FN028_01_UTCID08_ReadsAuthoritativeAssociationCeiling()
    {
        Assert.Equal(100, await new AllowanceAssociationQuestionLimitQueryHandler(Actions(), _actor).Handle(new(TestData.TenantId), default));
        Assert.Equal(("questions", TestData.TenantId), Assert.Single(_quota.Calls));
    }
}
