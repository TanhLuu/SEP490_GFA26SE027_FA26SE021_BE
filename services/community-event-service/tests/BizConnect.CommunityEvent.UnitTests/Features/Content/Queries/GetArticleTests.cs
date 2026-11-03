using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticle;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-044-01 List and view news details
public sealed class GetArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestAccess access = new();

    private Task<ArticleResponse> Read(GetArticleQuery request, CancellationToken ct = default) =>
        new GetArticleQueryHandler(store, access).Handle(request, ct);

    [Fact, UnitCase("FN-044-01", "UTCID02", "N", Pre = "Valid stored state", Input = "GetArticle: returns Management Detail",
        Return = "Returns Management Detail", Exception = "None")]
    public async Task FN044_01_UTCID02_ReturnsManagementDetail()
    {
        var a = store.SeedArticle();

        var result = await Read(new(TestData.Tenant, a.ArticleId));

        Assert.Equal(a.ArticleId, result.ArticleId);
        Assert.Equal(CommunityPermissions.CONTENT_READ, Assert.Single(access.Calls).Permission);
    }
}
