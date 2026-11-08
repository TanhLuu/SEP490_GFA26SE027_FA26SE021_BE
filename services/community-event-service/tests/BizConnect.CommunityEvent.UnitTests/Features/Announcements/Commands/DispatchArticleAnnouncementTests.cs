using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchArticleAnnouncement;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands;

// FN-043-04 Deliver community announcements and lifecycle notices
public sealed class DispatchArticleAnnouncementTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    private Task<bool> Dispatch(DispatchArticleAnnouncementCommand request, CancellationToken ct = default) =>
        new DispatchArticleAnnouncementCommandHandler(store, store, client, unit, clock).Handle(request, ct);

    [Fact, UnitCase("FN-043-04", "UTCID01", "N", Pre = "Valid stored state", Input = "DispatchArticleAnnouncement: delivers And Queues Stable Continuation",
        Return = "Delivers And Queues Stable Continuation", Exception = "None")]
    public async Task FN043_04_UTCID01_DeliversAndQueuesStableContinuation()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);
        var m = AnnouncementData.Pending("CommunityArticlePublished", new { tenantId = TestData.Tenant, articleId = a.ArticleId, notifyReaders = true }, a.ArticleId);
        store.Messages.Add(m);
        client.MoreArticles = true;
        var h = new DispatchArticleAnnouncementCommandHandler(store, store, client, unit, clock);

        Assert.True(await h.Handle(new(), default));
        Assert.False(await h.Handle(new(), default));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
        Assert.Single(client.ArticlePages);
        var next = Assert.Single(unit.Messages);

        Assert.Equal(DispatchArticleAnnouncementCommandHandler.BatchId(m.EventId, 2), next.EventId);
    }

    [Fact, UnitCase("FN-043-04", "UTCID02", "A", Pre = "Valid stored state", Input = "DispatchArticleAnnouncement: suppresses Withdrawn Article",
        Return = "Suppresses Withdrawn Article", Exception = "None")]
    public async Task FN043_04_UTCID02_SuppressesWithdrawnArticle()
    {
        var a = store.SeedArticle(ArticleStatus.ARCHIVED);
        var m = AnnouncementData.Pending("CommunityArticlePublished", new { tenantId = TestData.Tenant, articleId = a.ArticleId, notifyReaders = true }, a.ArticleId);
        store.Messages.Add(m);

        await Dispatch(new());

        Assert.Empty(client.ArticlePages);
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
        Assert.Empty(unit.Messages);
    }

    [Fact, UnitCase("FN-043-04", "UTCID03", "A", Pre = "Valid stored state", Input = "DispatchArticleAnnouncement: schedules Retry Without Leaking Error",
        Return = "Schedules Retry Without Leaking Error", Exception = "None")]
    public async Task FN043_04_UTCID03_SchedulesRetryWithoutLeakingError()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);
        var m = AnnouncementData.Pending("CommunityArticlePublished", new { tenantId = TestData.Tenant, articleId = a.ArticleId, notifyReaders = true }, a.ArticleId);
        store.Messages.Add(m);
        client.Failure = new Exception("private diagnostic");

        await Dispatch(new());

        Assert.Equal(OutboxStatus.FAILED, m.Status);
        Assert.Equal("ARTICLE_ANNOUNCEMENT_UNAVAILABLE", m.LastError);
        Assert.True(m.NextAttemptAt > clock.Now);
        Assert.Empty(unit.Messages);
    }

    [Fact, UnitCase("FN-043-04", "UTCID15", "N", Pre = "Published article 'Chính sách thuế mới' with a summary", Input = "DispatchArticleAnnouncement",
        Return = "Members are told the article title and its summary", Exception = "None")]
    public async Task FN043_04_UTCID15_NoticeNamesTheArticle()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);
        a.Title = "Chính sách thuế mới";
        a.Summary = "Giảm thuế cho ngành bao bì từ tháng 12.";
        store.Messages.Add(AnnouncementData.Pending("CommunityArticlePublished", new { tenantId = TestData.Tenant, articleId = a.ArticleId, notifyReaders = true }, a.ArticleId));

        await Dispatch(new());

        Assert.Equal(("Tin mới: Chính sách thuế mới", "Giảm thuế cho ngành bao bì từ tháng 12."), Assert.Single(client.ArticleTexts));
    }

    [Fact, UnitCase("FN-043-04", "UTCID16", "B", Pre = "Article title of 300 characters, no summary", Input = "build the notice text",
        Return = "Title cut to 300 characters; generic body used", Exception = "None")]
    public void FN043_04_UTCID16_LongTitleIsCutAndBodyFallsBack()
    {
        Assert.Equal(300, ArticleNoticeText.Title(new string('a', 300)).Length);
        Assert.Equal(ArticleNoticeText.FallbackBody, ArticleNoticeText.Body(null));
    }
}
