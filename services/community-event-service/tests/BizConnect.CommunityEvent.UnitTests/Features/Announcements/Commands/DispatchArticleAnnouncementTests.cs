using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchArticleAnnouncement;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands;

// FN-043-02 Publish, archive and restore articles
public sealed class DispatchArticleAnnouncementTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    private Task<bool> Dispatch(DispatchArticleAnnouncementCommand request, CancellationToken ct = default) =>
        new DispatchArticleAnnouncementCommandHandler(store, store, client, unit, clock).Handle(request, ct);

    [Fact, UnitCase("FN-043-02", "UTCID05", "N", Pre = "Published article; announcement queued; more readers than one page", Input = "Dispatch twice",
        Return = "First page delivered and announcement PUBLISHED; one continuation for page 2 queued; second run finds nothing", Exception = "None")]
    public async Task FN043_02_UTCID05_DeliversAndQueuesStableContinuation()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);
        var m = AnnouncementData.Pending("CommunityArticlePublished", new { tenantId = TestData.Tenant, articleId = a.ArticleId }, a.ArticleId);
        store.Messages.Add(m);
        client.MoreArticles = true;
        var h = new DispatchArticleAnnouncementCommandHandler(store, store, client, unit, clock);

        Assert.True(await h.Handle(new(), default));
        Assert.False(await h.Handle(new(), default));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
        Assert.Single(client.ArticlePages);
        var next = Assert.Single(unit.Messages);

        Assert.Equal(DispatchArticleAnnouncementCommandHandler.BatchId(m.EventId, 2), next.EventId);
        Assert.Equal(2, next.PayloadVersion);
        Assert.False(System.Text.Json.JsonDocument.Parse(next.Payload).RootElement.TryGetProperty("notifyReaders", out _));
    }

    [Fact, UnitCase("FN-043-02", "UTCID08", "A", Pre = "Announcement queued for an article that is now ARCHIVED", Input = "Dispatch",
        Return = "Nothing delivered; announcement closed as PUBLISHED; no continuation", Exception = "None")]
    public async Task FN043_02_UTCID08_SuppressesWithdrawnArticle()
    {
        var a = store.SeedArticle(ArticleStatus.ARCHIVED);
        var m = AnnouncementData.Pending("CommunityArticlePublished", new { tenantId = TestData.Tenant, articleId = a.ArticleId }, a.ArticleId);
        store.Messages.Add(m);

        await Dispatch(new());

        Assert.Empty(client.ArticlePages);
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
        Assert.Empty(unit.Messages);
    }

    [Fact, UnitCase("FN-043-02", "UTCID09", "A", Pre = "Published article announcement queued; notification service fails", Input = "Dispatch",
        Return = "Announcement FAILED with code ARTICLE_ANNOUNCEMENT_UNAVAILABLE (no internal error text); retry scheduled", Exception = "None")]
    public async Task FN043_02_UTCID09_SchedulesRetryWithoutLeakingError()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);
        var m = AnnouncementData.Pending("CommunityArticlePublished", new { tenantId = TestData.Tenant, articleId = a.ArticleId }, a.ArticleId);
        store.Messages.Add(m);
        client.Failure = new Exception("private diagnostic");

        await Dispatch(new());

        Assert.Equal(OutboxStatus.FAILED, m.Status);
        Assert.Equal("ARTICLE_ANNOUNCEMENT_UNAVAILABLE", m.LastError);
        Assert.True(m.NextAttemptAt > clock.Now);
        Assert.Empty(unit.Messages);
    }

}
