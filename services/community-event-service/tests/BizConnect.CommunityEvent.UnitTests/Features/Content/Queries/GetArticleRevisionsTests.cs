using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevisions;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-043-03 View versions and read statistics
public sealed class GetArticleRevisionsTests
{
    private readonly ContentStore store = new();
    private readonly TestRequests requests = new();

    [Fact, UnitCase("FN-043-03", "UTCID02", "N", Pre = "Article with one captured revision", Input = "AA lists revisions",
        Return = "One revision listed after the management access check", Exception = "None")]
    public async Task FN043_03_UTCID02_ReadsThroughManagementBoundary()
    {
        var a = TestData.Article();
        requests.Returns(a);
        store.AddRevision(ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now));

        var result = await new GetArticleRevisionsQueryHandler(requests, store).Handle(new(TestData.Tenant, a.ArticleId, 1), default);

        Assert.Single(result);
        Assert.Single(requests.Calls);
    }

    [Fact, UnitCase("FN-043-03", "UTCID06", "B", Pre = "Article has one captured revision", Input = "GetArticleRevisions page 0 (min 1)",
        Return = "No page returned", Exception = "ArgumentException")]
    public async Task FN043_03_UTCID06_PageZeroIsRejected()
    {
        var a = TestData.Article();
        requests.Returns(a);
        store.AddRevision(ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now));

        await Assert.ThrowsAsync<ArgumentException>(() => new GetArticleRevisionsQueryHandler(requests, store).Handle(new(TestData.Tenant, a.ArticleId, 0), default));
    }
}
