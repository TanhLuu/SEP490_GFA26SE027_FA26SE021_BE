using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevision;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.GetArticleRevision;

public sealed class GetArticleRevisionQueryHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestRequests requests = new();

    [Fact]
    public async Task ReadsThroughManagementBoundary()
    {
        var a = TestData.Article();
        requests.Returns(a);
        store.AddRevision(ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now));

        var result = await new GetArticleRevisionQueryHandler(requests, store).Handle(new(TestData.Tenant, a.ArticleId, store.Revisions[0].RevisionId), default);

        Assert.Equal(a.ArticleId, result.Content.ArticleId);
        Assert.Single(requests.Calls);
    }

    [Fact]
    public async Task UnknownRevisionIsNotFound()
    {
        var a = TestData.Article();
        requests.Returns(a);
        store.AddRevision(ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now));

        await Assert.ThrowsAsync<NotFoundException>(() => new GetArticleRevisionQueryHandler(requests, store).Handle(new(TestData.Tenant, a.ArticleId, Guid.NewGuid()), default));
    }
}
