using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticle;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-044-01 View news list and details
public sealed class GetAvailableArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    private Task<ArticleResponse> Read(GetAvailableArticleQuery request, CancellationToken ct = default) =>
        new GetAvailableArticleQueryHandler(requests, store, actor).Handle(request, ct);

    [Fact, UnitCase("FN-044-01", "UTCID01", "N", Pre = "Published PUBLIC article", Input = "Reader opens the article",
        Return = "Article returned without a membership lookup", Exception = "None")]
    public async Task FN044_01_UTCID01_ReadsPublishedPublicWithoutMembershipLookup()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);

        var result = await Read(new(TestData.Tenant, a.ArticleId));

        Assert.Equal(a.ArticleId, result.ArticleId);
        Assert.Empty(requests.Calls);
    }
}
