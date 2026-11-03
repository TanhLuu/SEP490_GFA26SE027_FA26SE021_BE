using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticle;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-044-01 List and view news details
public sealed class GetAvailableArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    private Task<ArticleResponse> Read(GetAvailableArticleQuery request, CancellationToken ct = default) =>
        new GetAvailableArticleQueryHandler(requests, store, actor).Handle(request, ct);

    [Fact, UnitCase("FN-044-01", "UTCID04", "N", Pre = "Valid stored state", Input = "GetAvailableArticle: reads Published Public Without Membership Lookup",
        Return = "Reads Published Public Without Membership Lookup", Exception = "None")]
    public async Task FN044_01_UTCID04_ReadsPublishedPublicWithoutMembershipLookup()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);

        var result = await Read(new(TestData.Tenant, a.ArticleId));

        Assert.Equal(a.ArticleId, result.ArticleId);
        Assert.Empty(requests.Calls);
    }
}
