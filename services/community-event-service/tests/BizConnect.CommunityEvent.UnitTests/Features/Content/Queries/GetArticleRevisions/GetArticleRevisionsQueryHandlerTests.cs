using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevisions;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.GetArticleRevisions;

public sealed class GetArticleRevisionsQueryHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestRequests requests = new();

    [Fact]
    public async Task ReadsThroughManagementBoundary()
    {
        var a = TestData.Article();
        requests.Returns(a);
        store.AddRevision(ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now));

        var result = await new GetArticleRevisionsQueryHandler(requests, store).Handle(new(TestData.Tenant, a.ArticleId, 1), default);

        Assert.Single(result);
        Assert.Single(requests.Calls);
    }

    [Fact]
    public async Task PageZeroIsRejected()
    {
        var a = TestData.Article();
        requests.Returns(a);
        store.AddRevision(ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now));

        await Assert.ThrowsAsync<ArgumentException>(() => new GetArticleRevisionsQueryHandler(requests, store).Handle(new(TestData.Tenant, a.ArticleId, 0), default));
    }
}
