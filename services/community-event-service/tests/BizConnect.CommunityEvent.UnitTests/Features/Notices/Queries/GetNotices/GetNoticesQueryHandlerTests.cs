using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNoticeRecipients;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNotices;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Queries.GetNotices;

public sealed class GetNoticesQueryHandlerTests
{
    private readonly NoticeStore store = new();

    [Fact]
    public async Task ListShowsReadStatistics()
    {
        store.Seed(NoticeData.Notice(), NoticeStatus.SENT, NoticeData.Owner(1), NoticeData.Owner(2), NoticeData.Owner(3));
        foreach (var recipient in store.Recipients.Take(2))
            NoticeRecipientRules.MarkRead(recipient, TestData.Now);

        var page = await new GetNoticesQueryHandler(store, new TestAccess(), new TestClock()).Handle(new(TestData.Tenant), default);

        var view = Assert.Single(page.Items);
        Assert.Equal((3, 2, (string?)null), (view.RecipientCount, view.ReadCount, view.ReminderBlockedBy));
    }
}
