using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Commands.DispatchNoticeDelivery;
/// <summary>
/// Delivery: resolves one page (100 member companies) of the audience, notifies its owner accounts, then freezes the new
/// recipients; the next page or SENT follows. Reminder: notifies up to 500 unread recipients per step. Notifications
/// carry a deterministic batch id and go out before any database change, so a retried step never loses or duplicates one.
/// </summary>
public sealed class DispatchNoticeDeliveryCommandHandler(INoticeDeliveryStore delivery, INoticeStore notices, INoticeRecipientStore recipients,
    INoticeAudienceDirectory audience, INoticeDeliveryClient client, IOutboxStore outbox, TimeProvider clock,
    ICommunityPackagePolicy tenants, IEventAnnouncementClient members) : IRequestHandler<DispatchNoticeDeliveryCommand, bool>
{
    public Task<bool> Handle(DispatchNoticeDeliveryCommand command, CancellationToken ct) => delivery.WithNoticeDeliveryAsync(clock.GetUtcNow(), async message =>
    {
        if (message is null)
            return false;
        var now = clock.GetUtcNow();
        try
        {
            using var payload = JsonDocument.Parse(message.Payload);
            var root = payload.RootElement;
            var notice = await notices.FindAsync(root.GetProperty("tenantId").GetGuid(), root.GetProperty("noticeId").GetGuid(), ct);
            var reach = notice is null ? MemberReach.Ended : await MemberInvitations.ReachAsync(tenants, notice.TenantId, message.OccurredAt, ct);
            if (reach == MemberReach.Waiting)
            {
                MemberInvitations.Settled(message, false, reach, now);
                return true;
            }

            // A closed association, or one closed since, sends nothing, but the notice still reaches its recipients' list in the app and is finished.
            if (notice is not null && message.EventType == NoticeMessages.Sent)
                await DeliverPageAsync(notice, reach == MemberReach.Open, root.GetProperty("page").GetInt32(),
                    root.TryGetProperty("after", out var last) && last.ValueKind == JsonValueKind.String ? last.GetGuid() : null, now, ct);
            else if (notice is not null && reach == MemberReach.Open && message.EventType == NoticeMessages.Reminder)
                await RemindAsync(notice, root.GetProperty("originalEventId").GetGuid(),
                    root.TryGetProperty("after", out var after) && after.ValueKind == JsonValueKind.String ? after.GetGuid() : null,
                    message.LastError is not null || root.TryGetProperty("late", out var late) && late.GetBoolean(), now, ct);
            OutboxMessageRules.MarkPublished(message, now);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            OutboxMessageRules.ScheduleRetry(message, "NOTICE_DELIVERY_UNAVAILABLE", now);
        }

        return true;
    }, ct);

    private async Task DeliverPageAsync(AssociationNotice notice, bool notify, int page, Guid? after, DateTimeOffset now, CancellationToken ct)
    {
        if (page is < 1 or > 10000)
            throw new InvalidOperationException();
        var found = await audience.PageAsync(notice, page, after, ct);
        if (notify && found.Owners.Count > 0)
        {
            var (title, body) = NoticeMessages.Text(notice, reminder: false);
            await client.NotifyAsync(notice.TenantId, notice.NoticeId, BatchId($"community-notice:{notice.NoticeId:D}:{page}"), title, body,
                found.Owners.Select(x => x.AccountId).Distinct().ToArray(), ct);
        }
        var added = await recipients.AddNewAsync(notice, found.Owners, now, ct);
        AssociationNoticeRules.AddDelivered(notice, added.Count);
        if (found.HasMore)
        {
            var next = BatchId($"community-notice-step:{notice.NoticeId:D}:{page + 1}");
            outbox.Append(OutboxMessageRules.CreatePending(new MessageData(next, NoticeMessages.Sent, 1,
                JsonSerializer.Serialize(new { eventId = next, tenantId = notice.TenantId, noticeId = notice.NoticeId, page = page + 1, after = found.NextAfter }), now,
                "AssociationNotice", notice.NoticeId)));
        }
        else
            AssociationNoticeRules.MarkSent(notice, now);
    }

    private async Task RemindAsync(AssociationNotice notice, Guid original, Guid? after, bool late, DateTimeOffset now, CancellationToken ct)
    {
        var accounts = await recipients.UnreadAccountsAsync(notice.TenantId, notice.NoticeId, after, NoticeMessages.ReminderBatch, ct);
        if (accounts.Count == 0)
            return;
        var (title, body) = NoticeMessages.Text(notice, reminder: true);
        // A reminder that has waited no longer goes to those who left the association meanwhile.
        var told = late ? accounts.Intersect(await members.MemberOwnersAsync(notice.TenantId, ct)).ToArray() : accounts;
        if (told.Count > 0)
            await client.NotifyAsync(notice.TenantId, notice.NoticeId, BatchId($"community-notice-reminder:{original:D}:{after:D}"), title, body, told, ct);
        if (accounts.Count < NoticeMessages.ReminderBatch)
            return;
        var next = BatchId($"community-notice-reminder-step:{original:D}:{accounts[^1]:D}");
        outbox.Append(OutboxMessageRules.CreatePending(new MessageData(next, NoticeMessages.Reminder, 1,
            JsonSerializer.Serialize(new { eventId = next, originalEventId = original, tenantId = notice.TenantId, noticeId = notice.NoticeId, after = accounts[^1], late }),
            now, "AssociationNotice", notice.NoticeId)));
    }

    public static Guid BatchId(string key) => new(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16));
}
