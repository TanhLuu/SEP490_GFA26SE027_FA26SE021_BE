using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticles;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-044-01 List and view news details
public sealed class GetArticlesTests
{
    private readonly ContentStore store = new();
    private readonly TestAccess access = new();

    [Fact, UnitCase("FN-044-01", "UTCID03", "N", Pre = "Valid stored state", Input = "GetArticles: forwards Filter And Page",
        Return = "Forwards Filter And Page", Exception = "None")]
    public async Task FN044_01_UTCID03_ForwardsFilterAndPage()
    {
        store.Articles.Add(TestData.Article());

        var result = await new GetArticlesQueryHandler(store, access).Handle(new(TestData.Tenant, new ContentQuery { Search = "Business", PageSize = 1 }), default);

        Assert.Single(result.Items);
        Assert.Equal(1, result.PageSize);
        Assert.Null(store.LastReader);
        Assert.Single(access.Calls);
    }
}
