using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementMembers;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Insights.Queries.ReadEngagementMembers;

public sealed class ReadEngagementMembersQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();

    private Task<EngagementMemberPage> Handle(Guid tenant, Guid? after = null, int size = 20) =>
        new ReadEngagementMembersQueryHandler(new FakeInsights(_store)).Handle(new(tenant, after, size), default);

    [Fact]
    public async Task ReturnsEngagementMembersPage()
    {
        var result = await Handle(TestData.TenantId);

        Assert.NotNull(result);
    }
}
