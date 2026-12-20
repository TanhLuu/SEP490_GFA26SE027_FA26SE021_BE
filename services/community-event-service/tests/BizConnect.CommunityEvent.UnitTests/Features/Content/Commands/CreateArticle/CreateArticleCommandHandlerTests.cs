using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.CreateArticle;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.CreateArticle;

public sealed class CreateArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<ArticleResponse> Create(CreateArticleCommand request, CancellationToken ct = default) =>
        new CreateArticleCommandHandler(store, unit, actor, access, clock, store).Handle(request, ct);

    [Fact]
    public void CoverAndDocumentsShareTenSlotsAndVideoLinksDoNotUseFileSlots()
    {
        var files = Enumerable.Range(0, 10)
            .Select(i => new MediaMetadata(i == 0 ? ArticleMediaType.IMAGE : ArticleMediaType.FILE, ObjectKey: Guid.NewGuid().ToString("D")))
            .Append(new MediaMetadata(ArticleMediaType.VIDEO_LINK, ExternalUrl: "https://example.org/video"))
            .ToArray();
        var now = clock.GetUtcNow();
        var article = ArticleRules.Create(TestData.Tenant, Guid.NewGuid(), "News", null, "Body", ContentVisibility.PUBLIC, files, now);
        ArticleRules.Presentation(article, "MARKDOWN", files[0].ObjectKey);
        ArticleRules.Publish(article, now);

        Assert.Equal(11, article.Media.Count);
        Assert.Throws<ArgumentException>(() => ArticleRules.Update(article, "Changed", null, "Body", ContentVisibility.PUBLIC,
            [.. files, new MediaMetadata(ArticleMediaType.FILE, ObjectKey: Guid.NewGuid().ToString("D"))], now));
        Assert.Equal("News", article.Title);
        Assert.Equal(11, article.Media.Count);
    }

    [Fact]
    public async Task RejectsElevenFilesBeforeSavingDraft()
    {
        var files = Enumerable.Range(0, 11)
            .Select(_ => new MediaMetadata(ArticleMediaType.IMAGE, ObjectKey: Guid.NewGuid().ToString("D"))).ToArray();
        await Assert.ThrowsAsync<ArgumentException>(() => Create(new(TestData.Tenant, new("News", "Body", ContentVisibility.PUBLIC, Media: files))));
        Assert.Empty(store.Articles);
        Assert.Equal(0, unit.Saves);
    }

    [Fact]
    public async Task StoresDraft()
    {
        var result = await Create(new(TestData.Tenant, new("News", "Body", ContentVisibility.PUBLIC)));

        Assert.Equal("News", result.Title);
        Assert.Equal(ArticleStatus.DRAFT, result.Status);
        Assert.Single(store.Articles);
        Assert.Equal(1, unit.Saves);
        Assert.Equal(CommunityPermissions.CONTENT_MANAGE, Assert.Single(access.Calls).Permission);
    }

    [Fact]
    public async Task MemberWithoutManagePermissionIsRefused()
    {
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Create(new(TestData.Tenant, new("News", "Body", ContentVisibility.PUBLIC))));
        Assert.Empty(store.Articles);
        Assert.Equal(0, unit.Saves);
    }
}
