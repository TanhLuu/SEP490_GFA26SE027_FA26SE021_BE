using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.DeleteArticle;
/// <summary>Deletion accepts any article state but must reject an outdated version.</summary>
[Trait("Scope", "Core")]
public sealed class DeleteArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();

    private Task Delete(DeleteArticleCommand request, CancellationToken ct = default) =>
        new DeleteArticleCommandHandler(store, unit, access).Handle(request, ct);

    [Trait("Type", "N")]
    [Theory]
    [InlineData(ArticleStatus.DRAFT)]
    [InlineData(ArticleStatus.PUBLISHED)]
    [InlineData(ArticleStatus.ARCHIVED)]
    public async Task DeletesTheSelectedArticleOnly(ArticleStatus status)
    {
        var target = store.SeedArticle(status);
        var other = store.SeedArticle();

        await Delete(new(TestData.Tenant, target.ArticleId, target.Version));

        Assert.Same(other, Assert.Single(store.Articles));
        Assert.Equal(1, unit.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionCannotDeleteANewerRevision()
    {
        var article = store.SeedArticle(ArticleStatus.PUBLISHED);

        await Assert.ThrowsAsync<ContentStateException>(() =>
            Delete(new(TestData.Tenant, article.ArticleId, article.Version + 1)));

        Assert.Same(article, Assert.Single(store.Articles));
        Assert.Equal(0, unit.Saves);
    }
}
