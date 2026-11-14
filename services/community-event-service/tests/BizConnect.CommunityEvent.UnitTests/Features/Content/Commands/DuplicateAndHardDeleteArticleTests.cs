using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DuplicateArticle;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-06 Duplicate an article into a draft
/// <summary>A published article is copied into a new draft to republish edited content, and any article can be deleted.</summary>
public sealed class DuplicateAndHardDeleteArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<Application.Features.Content.ArticleResponse> Duplicate(Guid articleId) =>
        new DuplicateArticleCommandHandler(store, unit, actor, access, clock).Handle(new(TestData.Tenant, articleId), default);

    [Fact, UnitCase("FN-043-06", "UTCID01", "N", Pre = "AA with CONTENT_MANAGE; PUBLISHED article, members only, with an image",
        Input = "Duplicate the article", Return = "New DRAFT with title + ' (bản sao)', same body, audience and file; source stays PUBLISHED; saved once")]
    public Task FN043_06_UTCID01_PublishedArticleIsCopiedToDraft() =>
        Duplicate_creates_a_draft_with_the_content_and_files_and_keeps_the_source(ArticleStatus.PUBLISHED);

    [Theory]
    [InlineData(ArticleStatus.ARCHIVED)]
    public async Task Duplicate_creates_a_draft_with_the_content_and_files_and_keeps_the_source(ArticleStatus status)
    {
        var file = Guid.NewGuid().ToString("D");
        var source = store.SeedArticle(status, ContentVisibility.MEMBERS_ONLY, [new(ArticleMediaType.IMAGE, "anh.png", file)]);

        var copy = await Duplicate(source.ArticleId);

        Assert.Equal(ArticleStatus.DRAFT, copy.Status);
        Assert.NotEqual(source.ArticleId, copy.ArticleId);
        Assert.Equal(source.Title + DuplicateArticleCommandHandler.TitleSuffix, copy.Title);
        Assert.Equal(source.Body, copy.Body);
        Assert.Equal(ContentVisibility.MEMBERS_ONLY, copy.Visibility);
        Assert.Equal(file, Assert.Single(store.Articles.Single(x => x.ArticleId == copy.ArticleId).Media).ObjectKey);
        Assert.Equal(status, source.Status);
        Assert.Equal(1, unit.Saves);
        Assert.Equal(CommunityPermissions.CONTENT_MANAGE, Assert.Single(access.Calls).Permission);
    }

    [Fact, UnitCase("FN-043-06", "UTCID02", "A", Pre = "AA with CONTENT_MANAGE; article does not exist in the association", Input = "Duplicate a random article id",
        Return = "No draft created", Exception = "NotFoundException")]
    public async Task FN043_06_UTCID02_MissingArticleIsNotFound() =>
        await Assert.ThrowsAsync<NotFoundException>(() => Duplicate(Guid.NewGuid()));

    [Theory]
    [InlineData(ArticleStatus.PUBLISHED)]
    [InlineData(ArticleStatus.ARCHIVED)]
    public async Task Published_and_archived_articles_can_be_deleted(ArticleStatus status)
    {
        var article = store.SeedArticle(status);

        await new DeleteArticleCommandHandler(store, unit, access).Handle(new(TestData.Tenant, article.ArticleId, 1), default);

        Assert.Empty(store.Articles);
        Assert.Equal(1, unit.Saves);
    }
}
