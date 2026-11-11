using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevision;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-043-03 View versions and read statistics
public sealed class GetArticleRevisionTests
{
    private readonly ContentStore store = new();
    private readonly TestRequests requests = new();

    [Fact, UnitCase("FN-043-03", "UTCID01", "N", Pre = "Article with one captured revision", Input = "AA opens that revision",
        Return = "Revision content returned after the management access check", Exception = "None")]
    public async Task FN043_03_UTCID01_ReadsThroughManagementBoundary()
    {
        var a = TestData.Article();
        requests.Returns(a);
        store.AddRevision(ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now));

        var result = await new GetArticleRevisionQueryHandler(requests, store).Handle(new(TestData.Tenant, a.ArticleId, store.Revisions[0].RevisionId), default);

        Assert.Equal(a.ArticleId, result.Content.ArticleId);
        Assert.Single(requests.Calls);
    }

    [Fact, UnitCase("FN-043-03", "UTCID04", "A", Pre = "Article has one captured revision", Input = "GetArticleRevision with an unknown revision id",
        Return = "No revision returned", Exception = "NotFoundException")]
    public async Task FN043_03_UTCID04_UnknownRevisionIsNotFound()
    {
        var a = TestData.Article();
        requests.Returns(a);
        store.AddRevision(ArticleRevisionRules.Capture(a, TestData.Account, TestData.Now));

        await Assert.ThrowsAsync<NotFoundException>(() => new GetArticleRevisionQueryHandler(requests, store).Handle(new(TestData.Tenant, a.ArticleId, Guid.NewGuid()), default));
    }
}
