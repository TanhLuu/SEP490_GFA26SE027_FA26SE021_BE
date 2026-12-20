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

        Assert.Single(result.Items);
        Assert.Single(requests.Calls);
    }

    [Theory]
    [InlineData(20, 1, 20)]
    [InlineData(20, 2, 0)]
    [InlineData(21, 2, 1)]
    public async Task TheTotalTellsWhetherAnotherPageExists(int saved, int page, int onPage)
    {
        var a = TestData.Article();
        requests.Returns(a);
        for (var i = 0; i < saved; i++)
        {
            var revision = ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now);
            revision.Version = i + 1;
            store.AddRevision(revision);
        }

        var result = await new GetArticleRevisionsQueryHandler(requests, store).Handle(new(TestData.Tenant, a.ArticleId, page), default);

        Assert.Equal((saved, onPage), ((int)result.TotalCount, result.Items.Count));
    }
}
