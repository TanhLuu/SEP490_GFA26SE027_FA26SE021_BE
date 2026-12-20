using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.CreateArticle;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.CreateArticle;

/// <summary>Creating a draft requires management permission and valid media within the shared file limit.</summary>
[Trait("Scope", "Core")]
public sealed class CreateArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<ArticleResponse> Create(CreateArticleCommand request, CancellationToken ct = default) =>
        new CreateArticleCommandHandler(store, unit, actor, access, clock, store).Handle(request, ct);

    private MediaMetadata Uploaded(int index)
    {
        var image = index == 0;
        var file = new ArticleFile
        {
            FileId = Guid.NewGuid(), TenantId = TestData.Tenant, UploadedByAccountId = TestData.Account,
            FileName = image ? "cover.png" : $"file-{index}.pdf", ContentType = image ? "image/png" : "application/pdf"
        };
        store.Files[file.FileId] = (file, [1, 2, 3, 4]);
        return new(image ? ArticleMediaType.IMAGE : ArticleMediaType.FILE, ObjectKey: file.FileId.ToString("D"));
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task CoverAndDocumentsShareTenSlotsAndVideoLinksDoNotUseFileSlots()
    {
        var media = Enumerable.Range(0, 10).Select(Uploaded)
            .Append(new MediaMetadata(ArticleMediaType.VIDEO_LINK, ExternalUrl: "https://example.org/video"))
            .ToArray();

        await Create(new(TestData.Tenant, new("News", "Body", ContentVisibility.PUBLIC,
            Media: media, BodyFormat: "MARKDOWN", CoverObjectKey: media[0].ObjectKey)));

        var article = Assert.Single(store.Articles);
        Assert.Equal(media[0].ObjectKey, article.CoverObjectKey);
        Assert.Equal(11, article.Media.Count);
        Assert.All(store.Files.Values, item => Assert.True(item.File.Retained));
        Assert.Equal(1, unit.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsElevenFilesBeforeSavingDraft()
    {
        // Every upload is valid so a missing file cannot mask a broken count check.
        var files = Enumerable.Range(0, 11).Select(Uploaded).ToArray();

        await Assert.ThrowsAsync<ArgumentException>(() => Create(new(TestData.Tenant,
            new("News", "Body", ContentVisibility.PUBLIC, Media: files))));

        Assert.Empty(store.Articles);
        Assert.Equal(0, unit.Saves);
    }

    [Trait("Type", "N")]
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

    [Trait("Type", "A")]
    [Fact]
    public async Task MemberWithoutManagePermissionIsRefused()
    {
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Create(new(TestData.Tenant, new("News", "Body", ContentVisibility.PUBLIC))));
        Assert.Empty(store.Articles);
        Assert.Equal(0, unit.Saves);
    }
}
