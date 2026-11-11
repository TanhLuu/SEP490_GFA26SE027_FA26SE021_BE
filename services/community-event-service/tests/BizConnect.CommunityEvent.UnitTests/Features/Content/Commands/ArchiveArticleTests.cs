using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.ArchiveArticle;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-02 Publish, archive and restore articles
public sealed class ArchiveArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<ArticleResponse> Archive(ArchiveArticleCommand request, CancellationToken ct = default) =>
        new ArchiveArticleCommandHandler(store, unit, unit, access, clock).Handle(request, ct);

    [Fact, UnitCase("FN-043-02", "UTCID01", "N", Pre = "Article PUBLISHED at version 1", Input = "Archive with version 1",
        Return = "Article ARCHIVED, version 2; saved once; withdrawal message queued", Exception = "None")]
    public async Task FN043_02_UTCID01_TransitionsAndPersists()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);
        unit.OnSave = store.Save;

        var result = await Archive(new(TestData.Tenant, a.ArticleId, 1));

        Assert.Equal(ArticleStatus.ARCHIVED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, unit.Saves);
        Assert.Single(unit.Messages);
    }

    [Fact, UnitCase("FN-043-02", "UTCID06", "A", Pre = "Article PUBLISHED at version 1", Input = "Archive with version 2",
        Return = "Article stays PUBLISHED; nothing saved or queued", Exception = "ContentStateException (stale version)")]
    public async Task FN043_02_UTCID06_RejectsStaleVersion()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);

        await Assert.ThrowsAsync<ContentStateException>(() => Archive(new(TestData.Tenant, a.ArticleId, 2)));
        Assert.Equal(ArticleStatus.PUBLISHED, a.Status);
        Assert.Empty(unit.Messages);
        Assert.Equal(0, unit.Saves);
    }
}
