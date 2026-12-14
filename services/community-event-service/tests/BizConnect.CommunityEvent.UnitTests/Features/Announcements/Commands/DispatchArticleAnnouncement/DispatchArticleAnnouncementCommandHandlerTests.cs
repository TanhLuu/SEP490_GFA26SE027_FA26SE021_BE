using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchArticleAnnouncement;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands.DispatchArticleAnnouncement;

public sealed class DispatchArticleAnnouncementCommandHandlerTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    private Task<bool> Dispatch(DispatchArticleAnnouncementCommand request, CancellationToken ct = default) =>
        new DispatchArticleAnnouncementCommandHandler(store, store, client, unit, clock).Handle(request, ct);

    [Fact]
    public async Task DeliversAndQueuesStableContinuation()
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

    [Fact]
    public async Task NextPageStartsAfterTheLastCompanyReached()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);
        var (last, reached) = (Guid.NewGuid(), Guid.NewGuid());
        store.Messages.Add(AnnouncementData.Pending("CommunityArticlePublished", new { tenantId = TestData.Tenant, articleId = a.ArticleId, page = 2, after = last }, a.ArticleId));
        (client.MoreArticles, client.NextArticleAfter) = (true, reached);

        await Dispatch(new());

        // Companies joining or leaving meanwhile cannot shift who the next page reaches.
        var next = System.Text.Json.JsonDocument.Parse(Assert.Single(unit.Messages).Payload).RootElement;
        Assert.Equal((last, 3, reached), (client.ArticleAfters.Single()!.Value, next.GetProperty("page").GetInt32(), next.GetProperty("after").GetGuid()));
    }

    [Fact]
    public async Task SuppressesWithdrawnArticle()
    {
        var a = store.SeedArticle(ArticleStatus.ARCHIVED);
        var m = AnnouncementData.Pending("CommunityArticlePublished", new { tenantId = TestData.Tenant, articleId = a.ArticleId }, a.ArticleId);
        store.Messages.Add(m);

        await Dispatch(new());

        Assert.Empty(client.ArticlePages);
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
        Assert.Empty(unit.Messages);
    }

    [Fact]
    public async Task SchedulesRetryWithoutLeakingError()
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
