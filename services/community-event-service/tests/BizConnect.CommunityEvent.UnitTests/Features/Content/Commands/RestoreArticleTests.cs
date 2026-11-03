using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.RestoreArticle;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-02 Publish, archive and restore news
public sealed class RestoreArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<ArticleResponse> Restore(RestoreArticleCommand request, CancellationToken ct = default) =>
        new RestoreArticleCommandHandler(store, store, unit, access, clock, actor).Handle(request, ct);

    [Fact, UnitCase("FN-043-02", "UTCID05", "N", Pre = "Valid stored state", Input = "RestoreArticle: transitions And Persists",
        Return = "Transitions And Persists", Exception = "None")]
    public async Task FN043_02_UTCID05_TransitionsAndPersists()
    {
        var a = store.SeedArticle(ArticleStatus.ARCHIVED);
        unit.OnSave = store.Save;

        var result = await Restore(new(TestData.Tenant, a.ArticleId, 1));

        Assert.Equal(ArticleStatus.PUBLISHED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, unit.Saves);
        Assert.Single(store.Revisions);
    }

    [Fact, UnitCase("FN-043-02", "UTCID06", "A", Pre = "Valid stored state", Input = "RestoreArticle: rejects Stale Version",
        Return = "No result; mutation is rejected", Exception = "ContentStateException")]
    public async Task FN043_02_UTCID06_RejectsStaleVersion()
    {
        var a = store.SeedArticle(ArticleStatus.ARCHIVED);

        await Assert.ThrowsAsync<ContentStateException>(() => Restore(new(TestData.Tenant, a.ArticleId, 2)));
        Assert.Equal(ArticleStatus.ARCHIVED, a.Status);
        Assert.Empty(unit.Messages);
        Assert.Equal(0, unit.Saves);
    }
}
