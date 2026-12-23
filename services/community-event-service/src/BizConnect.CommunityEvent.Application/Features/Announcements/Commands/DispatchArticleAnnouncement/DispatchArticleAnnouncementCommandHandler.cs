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
public sealed class DispatchArticleAnnouncementCommandHandler(IAnnouncementDeliveryStore delivery, IAnnouncementObjectStore objects, IArticleAnnouncementClient client, IOutboxStore outbox, TimeProvider clock, ICommunityPackagePolicy tenants) : IRequestHandler<DispatchArticleAnnouncementCommand, bool>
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
            var reach = await MemberInvitations.ReachAsync(tenants, tenant, message.OccurredAt, ct);
            var article = await objects.ArticleAsync(tenant, articleId, ct);
            // An article withdrawn before delivery must not notify its readers.
            if (MemberInvitations.Settled(message, article?.Status != ArticleStatus.PUBLISHED, reach, clock.GetUtcNow()))
                return true;
            var original = payload.RootElement.TryGetProperty("originalEventId", out var origin) ? origin.GetGuid() : message.EventId;
            var page = payload.RootElement.TryGetProperty("page", out var cursor) ? cursor.GetInt32() : 1;
            if (page is < 1 or > 10000)
                throw new InvalidOperationException();
            var after = payload.RootElement.TryGetProperty("after", out var last) && last.ValueKind == JsonValueKind.String ? last.GetGuid() : (Guid?)null;
            var delivered = await client.DeliverPageAsync(tenant, articleId, ArticleNoticeText.Title(article!.Title), ArticleNoticeText.Body(article.Summary), original, page, after, ct);
            if (delivered.HasMore)
            {
                if (page == 10000)
                    throw new InvalidOperationException();
                var next = BatchId(original, page + 1);
                outbox.Append(OutboxMessageRules.CreatePending(new(next, "CommunityArticlePublished", 2, JsonSerializer.Serialize(new { eventId = next, originalEventId = original, tenantId = tenant, articleId, page = page + 1, after = delivered.NextAfter }), clock.GetUtcNow(), "Article", articleId)));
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
