using BizConnect.CommunityEvent.Domain.Rules;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Announcements;

namespace BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchArticleAnnouncement;
public sealed class DispatchArticleAnnouncementCommandHandler(IAnnouncementDeliveryStore delivery, IAnnouncementObjectStore objects, IArticleAnnouncementClient client, IOutboxStore outbox, TimeProvider clock) : IRequestHandler<DispatchArticleAnnouncementCommand, bool>
{
    public Task<bool> Handle(DispatchArticleAnnouncementCommand command, CancellationToken ct) => delivery.WithArticleAnnouncementAsync(clock.GetUtcNow(), async message =>
    {
        if (message is null)
            return false;
        try
        {
            using var payload = JsonDocument.Parse(message.Payload);
            var tenant = payload.RootElement.GetProperty("tenantId").GetGuid();
            var articleId = payload.RootElement.GetProperty("articleId").GetGuid();
            var article = await objects.ArticleAsync(tenant, articleId, ct);
            var original = payload.RootElement.TryGetProperty("originalEventId", out var origin) ? origin.GetGuid() : message.EventId;
            var page = payload.RootElement.TryGetProperty("page", out var cursor) ? cursor.GetInt32() : 1;
            if (page is < 1 or > 10000)
                throw new InvalidOperationException();
            // Withdrawn articles do not notify; old outbox documents lack the opt-in marker.
            if (article is not null && article.Status == ArticleStatus.PUBLISHED && await client.DeliverPageAsync(tenant, articleId, ArticleNoticeText.Title(article.Title), ArticleNoticeText.Body(article.Summary), original, page, ct))
            {
                if (page == 10000)
                    throw new InvalidOperationException();
                var next = BatchId(original, page + 1);
                outbox.Append(OutboxMessageRules.CreatePending(new(next, "CommunityArticlePublished", 1, JsonSerializer.Serialize(new { eventId = next, originalEventId = original, tenantId = tenant, articleId, notifyReaders = true, page = page + 1 }), clock.GetUtcNow(), "Article", articleId)));
            }

            OutboxMessageRules.MarkPublished(message, clock.GetUtcNow());
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            OutboxMessageRules.ScheduleRetry(message, "ARTICLE_ANNOUNCEMENT_UNAVAILABLE", clock.GetUtcNow());
        }

        return true;
    }, ct);
    public static Guid BatchId(Guid eventId, int page) => new(SHA256.HashData(Encoding.UTF8.GetBytes($"community-article:{eventId:D}:{page}")).AsSpan(0, 16));
}
