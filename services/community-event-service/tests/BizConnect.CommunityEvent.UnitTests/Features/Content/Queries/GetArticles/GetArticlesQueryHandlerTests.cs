using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticles;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.GetArticles;

public sealed class GetArticlesQueryHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestAccess access = new();

    private Task<PageResult<ArticleSummary>> List(ContentQuery query) => new GetArticlesQueryHandler(store, access).Handle(new(TestData.Tenant, query), default);

    [Fact]
    public async Task AdministratorSeesEveryStatusWithoutReaderFilter()
    {
        store.SeedArticle(ArticleStatus.DRAFT);
        store.SeedArticle(ArticleStatus.PUBLISHED, ContentVisibility.MEMBERS_ONLY);

        var page = await List(new());

        Assert.Equal(2, page.TotalCount);
        Assert.Null(store.LastReader);
    }

}
