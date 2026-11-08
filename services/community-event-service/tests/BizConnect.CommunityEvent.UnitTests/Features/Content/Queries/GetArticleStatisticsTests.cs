using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleStatistics;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-043-03 View versions and read statistics
public sealed class GetArticleStatisticsTests
{
    private readonly ContentStore store = new();
    private readonly TestRequests requests = new();
    private readonly NoticeAudience members = new();

    [Fact, UnitCase("FN-043-03", "UTCID03", "N", Pre = "Valid stored state", Input = "GetArticleStatistics: reads Through Management Boundary",
        Return = "Reads Through Management Boundary", Exception = "None")]
    public async Task FN043_03_UTCID03_ReadsThroughManagementBoundary()
    {
        var a = TestData.Article();
        requests.Returns(a);
        store.AddRevision(ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now));

        var result = await new GetArticleStatisticsQueryHandler(requests, store, members).Handle(new(TestData.Tenant, a.ArticleId), default);

        Assert.Equal(0, result.UniqueReaders);
        Assert.Single(requests.Calls);
    }

    [Fact, UnitCase("FN-043-03", "UTCID06", "A", Pre = "Caller cannot manage this article", Input = "GetArticleStatistics",
        Return = "No statistics disclosed", Exception = "ForbiddenException")]
    public async Task FN043_03_UTCID06_StatisticsRequireManagementAccess()
    {
        var a = TestData.Article();
        requests.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => new GetArticleStatisticsQueryHandler(requests, store, members).Handle(new(TestData.Tenant, a.ArticleId), default));
        Assert.Single(requests.Calls);
    }

    [Fact, UnitCase("FN-043-03", "UTCID07", "N", Pre = "Association has 40 member owner accounts", Input = "GetArticleStatistics",
        Return = "Readers with member count 40 for the read rate", Exception = "None")]
    public async Task FN043_03_UTCID07_StatisticsCarryMemberCount()
    {
        var a = TestData.Article();
        requests.Returns(a);

        var result = await new GetArticleStatisticsQueryHandler(requests, store, members).Handle(new(TestData.Tenant, a.ArticleId), default);

        Assert.Equal(40, result.MemberCount);
    }

    [Fact, UnitCase("FN-043-03", "UTCID08", "B", Pre = "Membership service cannot count members", Input = "GetArticleStatistics",
        Return = "Readers still returned; member count null", Exception = "None")]
    public async Task FN043_03_UTCID08_MemberCountUnavailableDegrades()
    {
        var a = TestData.Article();
        requests.Returns(a);
        members.MemberCount = null;

        var result = await new GetArticleStatisticsQueryHandler(requests, store, members).Handle(new(TestData.Tenant, a.ArticleId), default);

        Assert.Equal((0L, (int?)null), (result.UniqueReaders, result.MemberCount));
    }
}
