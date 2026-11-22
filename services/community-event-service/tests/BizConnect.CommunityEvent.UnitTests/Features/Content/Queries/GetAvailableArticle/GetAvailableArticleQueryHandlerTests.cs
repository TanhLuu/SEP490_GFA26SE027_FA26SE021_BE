using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticle;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.GetAvailableArticle;

public sealed class GetAvailableArticleQueryHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    private Task<ArticleResponse> Read(GetAvailableArticleQuery request, CancellationToken ct = default) =>
        new GetAvailableArticleQueryHandler(requests, store, actor).Handle(request, ct);

    [Fact]
    public async Task ReadsPublishedPublicWithoutMembershipLookup()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);

        var result = await Read(new(TestData.Tenant, a.ArticleId));

        Assert.Equal(a.ArticleId, result.ArticleId);
        Assert.Empty(requests.Calls);
    }
}
