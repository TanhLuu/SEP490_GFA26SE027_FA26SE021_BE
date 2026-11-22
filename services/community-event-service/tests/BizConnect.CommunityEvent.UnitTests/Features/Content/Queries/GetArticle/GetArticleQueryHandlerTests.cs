using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticle;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.GetArticle;

public sealed class GetArticleQueryHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestAccess access = new();

    private Task<ArticleResponse> Get(Guid id) => new GetArticleQueryHandler(store, access).Handle(new(TestData.Tenant, id), default);

    [Fact]
    public async Task AdministratorSeesDraft()
    {
        var article = store.SeedArticle(ArticleStatus.DRAFT);

        var result = await Get(article.ArticleId);

        Assert.Equal((article.ArticleId, ArticleStatus.DRAFT), (result.ArticleId, result.Status));
        Assert.Equal(CommunityPermissions.CONTENT_READ, Assert.Single(access.Calls).Permission);
    }

    [Fact]
    public Task UnknownArticleIsNotFound() => Assert.ThrowsAsync<NotFoundException>(() => Get(Guid.NewGuid()));

    [Fact]
    public Task MemberWithoutReadPermissionIsRefused()
    {
        access.Failure = new ForbiddenException();
        return Assert.ThrowsAsync<ForbiddenException>(() => Get(store.SeedArticle().ArticleId));
    }
}
