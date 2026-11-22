using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceAssociationQuestionLimit;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Queries.AllowanceAssociationQuestionLimit;

public sealed class AllowanceAssociationQuestionLimitQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeTenantValidation _tenants=new();
    private readonly FakePlatformQuota _quota=new();
    private MembershipAllowanceActions Actions() => new(_store,_actor,_clock,_tenants,_quota);

    [Fact]
    public async Task ReadsAuthoritativeAssociationCeiling()
    {
        Assert.Equal(100, await new AllowanceAssociationQuestionLimitQueryHandler(Actions(), _actor).Handle(new(TestData.TenantId), default));
        Assert.Equal(("questions", TestData.TenantId), Assert.Single(_quota.Calls));
    }
}
