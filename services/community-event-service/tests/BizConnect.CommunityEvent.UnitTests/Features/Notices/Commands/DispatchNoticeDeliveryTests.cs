using System.Text.Json;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.DispatchNoticeDelivery;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Commands;

// FN-043-05 Send, remind and track association notices
public sealed class DispatchNoticeDeliveryTests
{
    private readonly NoticeStore store = new();
    private readonly NoticeAudience audience = new();
    private readonly NoticeClient client = new();
    private readonly TestUnit unit = new();

    private Task<bool> Dispatch() =>
        new DispatchNoticeDeliveryCommandHandler(store, store, store, audience, client, unit, new TestClock()).Handle(new(), default);

    private OutboxMessage Step(AssociationNotice notice, int page)
    {
        var message = AnnouncementData.Pending(NoticeMessages.Sent, new { tenantId = notice.TenantId, noticeId = notice.NoticeId, page }, notice.NoticeId);
        store.Messages.Add(message);
        return message;
    }

    [Fact, UnitCase("FN-043-05", "UTCID12", "B", Pre = "Page 1 already frozen (a retried step)", Input = "delivery step page 1 again",
        Return = "Same batch id re-sent; nobody recorded twice; count stays 2")]
    public async Task FN043_05_UTCID12_RetriedPageAddsNobodyTwice()
    {
        var notice = store.Seed(NoticeData.Notice(), NoticeStatus.SENDING, NoticeData.Owner(1), NoticeData.Owner(2));
        audience.Pages.Add(new([NoticeData.Owner(1), NoticeData.Owner(2)], false));
        Step(notice, 1);

        await Dispatch();

        Assert.Equal(DispatchNoticeDeliveryCommandHandler.BatchId($"community-notice:{notice.NoticeId:D}:1"), Assert.Single(client.Sent).Batch);
        Assert.Equal((2, 2, NoticeStatus.SENT), (store.Recipients.Count, notice.RecipientCount, notice.Status));
    }

    [Fact, UnitCase("FN-043-05", "UTCID06", "A", Pre = "Notification service unavailable", Input = "delivery step page 1",
        Return = "Step scheduled for retry; no recipient frozen", Exception = "None (retry recorded)")]
    public async Task FN043_05_UTCID06_NotificationFailureRetriesWithoutFreezing()
    {
        var notice = store.Seed(NoticeData.Notice());
        audience.Pages.Add(new([NoticeData.Owner(1)], false));
        client.Failure = new HttpRequestException();
        var message = Step(notice, 1);

        await Dispatch();

        Assert.Equal((OutboxStatus.FAILED, 0, 0), (message.Status, store.Recipients.Count, notice.RecipientCount));
    }

    [Fact, UnitCase("FN-043-05", "UTCID02", "N", Pre = "Sent notice with 3 recipients; the 2nd has read it", Input = "reminder step",
        Return = "Only the 2 unread accounts notified, prefixed 'Nhắc lại:'")]
    public async Task FN043_05_UTCID02_ReminderReachesOnlyUnread()
    {
        var notice = store.Seed(NoticeData.Notice(), NoticeStatus.SENT, NoticeData.Owner(1), NoticeData.Owner(2), NoticeData.Owner(3));
        NoticeRecipientRules.MarkRead(store.Recipients[1], TestData.Now);
        var original = Guid.NewGuid();
        store.Messages.Add(AnnouncementData.Pending(NoticeMessages.Reminder, new { originalEventId = original, tenantId = notice.TenantId, noticeId = notice.NoticeId }, notice.NoticeId));

        await Dispatch();

        var sent = Assert.Single(client.Sent);
        Assert.Equal("Nhắc lại: Dời đại hội", sent.Title);
        Assert.Equal([NoticeData.Owner(1).AccountId, NoticeData.Owner(3).AccountId], sent.Accounts);
        Assert.Empty(unit.Messages);
    }
}
