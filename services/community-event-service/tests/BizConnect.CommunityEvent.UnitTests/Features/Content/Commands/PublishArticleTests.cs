using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.PublishArticle;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-02 Publish, archive and restore news
public sealed class PublishArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<ArticleResponse> Publish(PublishArticleCommand request, CancellationToken ct = default) =>
        new PublishArticleCommandHandler(store, unit, unit, access, clock).Handle(request, ct);

    [Fact, UnitCase("FN-043-02", "UTCID03", "N", Pre = "Valid stored state", Input = "PublishArticle: transitions And Persists",
        Return = "Transitions And Persists", Exception = "None")]
    public async Task FN043_02_UTCID03_TransitionsAndPersists()
    {
        var a = store.SeedArticle(ArticleStatus.DRAFT);
        unit.OnSave = store.Save;

        var result = await Publish(new(TestData.Tenant, a.ArticleId, 1));

        Assert.Equal(ArticleStatus.PUBLISHED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, unit.Saves);
        Assert.Single(unit.Messages);
    }

    [Fact, UnitCase("FN-043-02", "UTCID04", "A", Pre = "Valid stored state", Input = "PublishArticle: rejects Stale Version",
        Return = "No result; mutation is rejected", Exception = "ContentStateException")]
    public async Task FN043_02_UTCID04_RejectsStaleVersion()
    {
        var a = store.SeedArticle(ArticleStatus.DRAFT);

        await Assert.ThrowsAsync<ContentStateException>(() => Publish(new(TestData.Tenant, a.ArticleId, 2)));
        Assert.Equal(ArticleStatus.DRAFT, a.Status);
        Assert.Empty(unit.Messages);
        Assert.Equal(0, unit.Saves);
    }

    [Fact, UnitCase("FN-043-02", "UTCID06", "N", Pre = "Draft article", Input = "PublishArticle with NotifyMembers = false",
        Return = "Published quietly: the queued event carries notifyReaders = false", Exception = "None")]
    public async Task FN043_02_UTCID06_PublishesQuietlyWhenAsked()
    {
        var a = store.SeedArticle(ArticleStatus.DRAFT);
        unit.OnSave = store.Save;

        await Publish(new(TestData.Tenant, a.ArticleId, 1, NotifyMembers: false));

        var message = Assert.Single(unit.Messages);
        Assert.False(System.Text.Json.JsonDocument.Parse(message.Payload).RootElement.GetProperty("notifyReaders").GetBoolean());
    }
}
