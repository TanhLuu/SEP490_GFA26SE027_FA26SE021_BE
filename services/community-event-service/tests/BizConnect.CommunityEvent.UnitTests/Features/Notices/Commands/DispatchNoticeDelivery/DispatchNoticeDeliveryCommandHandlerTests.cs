using System.Text.Json;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.DispatchNoticeDelivery;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Commands.DispatchNoticeDelivery;

public sealed class DispatchNoticeDeliveryCommandHandlerTests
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

    [Fact]
    public async Task RetriedPageAddsNobodyTwice()
    {
        var notice = store.Seed(NoticeData.Notice(), NoticeStatus.SENDING, NoticeData.Owner(1), NoticeData.Owner(2));
        audience.Pages.Add(new([NoticeData.Owner(1), NoticeData.Owner(2)], false));
        Step(notice, 1);

        await Dispatch();

        Assert.Equal(DispatchNoticeDeliveryCommandHandler.BatchId($"community-notice:{notice.NoticeId:D}:1"), Assert.Single(client.Sent).Batch);
        Assert.Equal((2, 2, NoticeStatus.SENT), (store.Recipients.Count, notice.RecipientCount, notice.Status));
    }

    [Fact]
    public async Task NextPageStartsAfterTheLastCompanyReached()
    {
        var notice = store.Seed(NoticeData.Notice());
        var last = Guid.NewGuid();
        audience.Pages.Add(new([NoticeData.Owner(1)], true, last));
        Step(notice, 1);

        await Dispatch();

        var next = JsonDocument.Parse(Assert.Single(unit.Messages).Payload).RootElement;
        Assert.Equal((2, last, (Guid?)null), (next.GetProperty("page").GetInt32(), next.GetProperty("after").GetGuid(), audience.RequestedAfter.Single()));
    }

    [Fact]
    public async Task NotificationFailureRetriesWithoutFreezing()
    {
        var notice = store.Seed(NoticeData.Notice());
        audience.Pages.Add(new([NoticeData.Owner(1)], false));
        client.Failure = new HttpRequestException();
        var message = Step(notice, 1);

        await Dispatch();

        Assert.Equal((OutboxStatus.FAILED, 0, 0), (message.Status, store.Recipients.Count, notice.RecipientCount));
    }

    [Fact]
    public async Task ReminderReachesOnlyUnread()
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
