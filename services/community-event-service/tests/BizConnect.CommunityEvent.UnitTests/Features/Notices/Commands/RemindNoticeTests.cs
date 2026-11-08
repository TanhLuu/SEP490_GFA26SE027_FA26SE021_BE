using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.RemindNotice;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Commands;

// FN-043-05 Send association notices and remind unread members
public sealed class RemindNoticeTests
{
    private readonly NoticeStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    private Task<NoticeView> Remind(AssociationNotice notice) =>
        new RemindNoticeCommandHandler(store, store, unit, unit, new TestAccess(), clock).Handle(new(TestData.Tenant, notice.NoticeId, notice.Version), default);

    private AssociationNotice Sent(int readers = 0)
    {
        var notice = store.Seed(NoticeData.Notice(), NoticeStatus.SENT, NoticeData.Owner(1), NoticeData.Owner(2), NoticeData.Owner(3));
        foreach (var recipient in store.Recipients.Take(readers))
            NoticeRecipientRules.MarkRead(recipient, TestData.Now);
        return notice;
    }

    [Fact, UnitCase("FN-043-05", "UTCID15", "N", Pre = "Sent notice, 1 of 3 read, never reminded", Input = "remind unread (version 1)",
        Return = "Reminder 1 recorded; next reminder blocked for 24 hours", Log = "Outbox CommunityNoticeReminder")]
    public async Task FN043_05_UTCID15_RecordsReminderAndQueuesIt()
    {
        var notice = Sent(readers: 1);

        var result = await Remind(notice);

        Assert.Equal((1, 1, "NOTICE_REMINDER_TOO_SOON"), (result.ReminderCount, result.ReadCount, result.ReminderBlockedBy));
        Assert.Equal(NoticeMessages.Reminder, Assert.Single(unit.Messages).EventType);
        Assert.Equal(1, store.ExpectedVersion);
    }

    [Fact, UnitCase("FN-043-05", "UTCID16", "A", Pre = "Reminded 23 hours ago", Input = "remind again", Return = "No reminder",
        Exception = "InputValidationException NOTICE_REMINDER_TOO_SOON")]
    public async Task FN043_05_UTCID16_RemindersAre24HoursApart()
    {
        var notice = Sent();
        notice.ReminderCount = 1;
        notice.LastRemindedAt = TestData.Now.AddHours(-23);

        Assert.Equal("NOTICE_REMINDER_TOO_SOON", (await Assert.ThrowsAsync<InputValidationException>(() => Remind(notice))).Code);
        Assert.Empty(unit.Messages);
    }

    [Fact, UnitCase("FN-043-05", "UTCID17", "A", Pre = "Every recipient has read the notice", Input = "remind unread", Return = "No reminder",
        Exception = "InputValidationException NOTICE_NOTHING_TO_REMIND")]
    public async Task FN043_05_UTCID17_NothingToRemind() =>
        Assert.Equal("NOTICE_NOTHING_TO_REMIND", (await Assert.ThrowsAsync<InputValidationException>(() => Remind(Sent(readers: 3)))).Code);

    [Fact, UnitCase("FN-043-05", "UTCID18", "A", Pre = "Notice still SENDING", Input = "remind unread", Return = "No reminder",
        Exception = "InputValidationException NOTICE_NOT_SENT")]
    public async Task FN043_05_UTCID18_OnlySentNoticesAreReminded()
    {
        var notice = store.Seed(NoticeData.Notice(), NoticeStatus.SENDING, NoticeData.Owner(1));

        Assert.Equal("NOTICE_NOT_SENT", (await Assert.ThrowsAsync<InputValidationException>(() => Remind(notice))).Code);
    }
}
