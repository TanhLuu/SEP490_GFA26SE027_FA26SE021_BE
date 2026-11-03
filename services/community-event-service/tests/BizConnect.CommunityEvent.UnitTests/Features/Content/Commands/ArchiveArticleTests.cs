using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.ArchiveArticle;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-02 Publish, archive and restore news
public sealed class ArchiveArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<ArticleResponse> Archive(ArchiveArticleCommand request, CancellationToken ct = default) =>
        new ArchiveArticleCommandHandler(store, unit, unit, access, clock).Handle(request, ct);

    [Fact, UnitCase("FN-043-02", "UTCID01", "N", Pre = "Valid stored state", Input = "ArchiveArticle: transitions And Persists",
        Return = "Transitions And Persists", Exception = "None")]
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

    [Fact, UnitCase("FN-043-02", "UTCID02", "A", Pre = "Valid stored state", Input = "ArchiveArticle: rejects Stale Version",
        Return = "No result; mutation is rejected", Exception = "ContentStateException")]
    public async Task FN043_02_UTCID02_RejectsStaleVersion()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);

        await Assert.ThrowsAsync<ContentStateException>(() => Archive(new(TestData.Tenant, a.ArticleId, 2)));
        Assert.Equal(ArticleStatus.PUBLISHED, a.Status);
        Assert.Empty(unit.Messages);
        Assert.Equal(0, unit.Saves);
    }
}
