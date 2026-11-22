using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DuplicateArticle;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.DuplicateArticle;
/// <summary>A published article is copied into a new draft to republish edited content, and any article can be deleted.</summary>
public sealed class DuplicateArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<Application.Features.Content.ArticleResponse> Duplicate(Guid articleId) =>
        new DuplicateArticleCommandHandler(store, unit, actor, access, clock).Handle(new(TestData.Tenant, articleId), default);

    [Theory]
    [InlineData(ArticleStatus.PUBLISHED)]
    [InlineData(ArticleStatus.ARCHIVED)]
    public async Task DuplicateCreatesADraftWithTheContentAndFilesAndKeepsTheSource(ArticleStatus status)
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

    [Fact]
    public async Task MissingArticleIsNotFound() =>
        await Assert.ThrowsAsync<NotFoundException>(() => Duplicate(Guid.NewGuid()));
}
