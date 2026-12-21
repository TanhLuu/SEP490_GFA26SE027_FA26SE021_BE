using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.UpdateArticle;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.UpdateArticle;

/// <summary>Editing preserves the previous revision and rejects stale changes.</summary>
[Trait("Scope", "Core")]
public sealed class UpdateArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<ArticleResponse> Update(Guid id, long version = 1, IReadOnlyList<MediaMetadata>? media = null) =>
        new UpdateArticleCommandHandler(store, unit, access, clock, actor, store, store)
            .Handle(new(TestData.Tenant, id, new(version, new("Updated news", "New body", ContentVisibility.MEMBERS_ONLY, Media: media))), default);

    private ArticleFile Uploaded()
    {
        var file = new ArticleFile { FileId = Guid.NewGuid(), TenantId = TestData.Tenant, UploadedByAccountId = TestData.Account, FileName = "plan.pdf", ContentType = "application/pdf", CreatedAt = TestData.Now };
        store.Files[file.FileId] = (file, [1, 2, 3, 4]);
        return file;
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task DraftIsUpdatedAndPreviousVersionKept()
    {
        var article = store.SeedArticle();

        var result = await Update(article.ArticleId);

        Assert.Equal(("Updated news", ContentVisibility.MEMBERS_ONLY), (result.Title, result.Visibility));
        Assert.Equal("Business news", JsonTitle(Assert.Single(store.Revisions).Snapshot));
        Assert.Equal(1, unit.Saves);
        Assert.Equal(CommunityPermissions.CONTENT_MANAGE, Assert.Single(access.Calls).Permission);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task PublishedArticleCanBeCorrected()
    {
        var article = store.SeedArticle(ArticleStatus.PUBLISHED);

        Assert.Equal(ArticleStatus.PUBLISHED, (await Update(article.ArticleId)).Status);
    }

    private static string JsonTitle(string snapshot) => System.Text.Json.JsonDocument.Parse(snapshot).RootElement.EnumerateObject()
        .First(p => p.Name.Equals("title", StringComparison.OrdinalIgnoreCase)).Value.GetString()!;

    [Trait("Type", "A")]
    [Fact]
    public async Task EleventhAttachmentCannotOverwriteAPublishedArticle()
    {
        var article = store.SeedArticle(ArticleStatus.PUBLISHED);
        var original = article.Title;
        var media = Enumerable.Range(0, 11)
            .Select(_ => new MediaMetadata(ArticleMediaType.FILE, "plan.pdf", Uploaded().FileId.ToString("D")))
            .ToArray();

        await Assert.ThrowsAsync<ArgumentException>(() => Update(article.ArticleId, article.Version, media));

        Assert.Equal(original, article.Title);
        Assert.Equal(ArticleStatus.PUBLISHED, article.Status);
        Assert.Empty(article.Media);
        Assert.Equal(0, unit.Saves);
    }
}
