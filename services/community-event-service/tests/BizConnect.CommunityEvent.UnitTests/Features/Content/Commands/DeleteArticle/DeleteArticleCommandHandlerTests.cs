using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DuplicateArticle;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.DeleteArticle;
/// <summary>A published article is copied into a new draft to republish edited content, and any article can be deleted.</summary>
public sealed class DeleteArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();

    private Task Delete(DeleteArticleCommand request, CancellationToken ct = default) =>
        new DeleteArticleCommandHandler(store, unit, access).Handle(request, ct);

    [Fact]
    public async Task DeletesDraftAndPublishedArticle()
    {
        var draft = store.SeedArticle();
        var published = store.SeedArticle(ArticleStatus.PUBLISHED);

        await Delete(new(TestData.Tenant, draft.ArticleId, 1));
        await Delete(new(TestData.Tenant, published.ArticleId, 1));

        Assert.Empty(store.Articles);
        Assert.Equal(2, unit.Saves);
    }

    [Theory]
    [InlineData(ArticleStatus.PUBLISHED)]
    [InlineData(ArticleStatus.ARCHIVED)]
    public async Task PublishedAndArchivedArticlesCanBeDeleted(ArticleStatus status)
    {
        var article = store.SeedArticle(status);

        await new DeleteArticleCommandHandler(store, unit, access).Handle(new(TestData.Tenant, article.ArticleId, 1), default);

        Assert.Empty(store.Articles);
        Assert.Equal(1, unit.Saves);
    }
}
