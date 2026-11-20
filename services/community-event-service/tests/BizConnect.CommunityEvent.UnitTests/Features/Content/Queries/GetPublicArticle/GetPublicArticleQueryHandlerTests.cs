using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetPublicArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.GetPublicArticle;

public sealed class GetPublicArticleQueryHandlerTests
{
    [Fact]
    public async Task ReadsArticleAsAnonymousVisitor()
    {
        var article = TestData.Article(ArticleStatus.PUBLISHED);
        var requests = new TestRequests();
        requests.Returns<Article>(article);

        var result = await new GetPublicArticleQueryHandler(requests).Handle(new(TestData.Tenant, article.ArticleId), default);

        Assert.Equal(article.ArticleId, result.ArticleId);
        Assert.Equal(new ReadArticleQuery(TestData.Tenant, article.ArticleId, false, true), Assert.Single(requests.Calls));
    }
}
