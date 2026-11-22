using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleStatistics;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.GetArticleStatistics;

public sealed class GetArticleStatisticsQueryHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestRequests requests = new();
    private readonly NoticeAudience members = new();

    [Fact]
    public async Task ReadsThroughManagementBoundary()
    {
        var a = TestData.Article();
        requests.Returns(a);
        store.AddRevision(ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now));

        var result = await new GetArticleStatisticsQueryHandler(requests, store, members).Handle(new(TestData.Tenant, a.ArticleId), default);

        Assert.Equal(0, result.UniqueReaders);
        Assert.Single(requests.Calls);
    }

    [Fact]
    public async Task StatisticsRequireManagementAccess()
    {
        var a = TestData.Article();
        requests.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => new GetArticleStatisticsQueryHandler(requests, store, members).Handle(new(TestData.Tenant, a.ArticleId), default));
        Assert.Single(requests.Calls);
    }

    [Fact]
    public async Task MemberCountUnavailableDegrades()
    {
        var a = TestData.Article();
        requests.Returns(a);
        members.MemberCount = null;

        var result = await new GetArticleStatisticsQueryHandler(requests, store, members).Handle(new(TestData.Tenant, a.ArticleId), default);

        Assert.Equal((0L, (int?)null), (result.UniqueReaders, result.MemberCount));
    }
}
