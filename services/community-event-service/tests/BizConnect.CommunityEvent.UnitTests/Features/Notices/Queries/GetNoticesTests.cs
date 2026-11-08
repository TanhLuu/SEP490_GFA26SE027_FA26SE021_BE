using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNoticeRecipients;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNotices;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Queries;

// FN-043-05 Send association notices and remind unread members
public sealed class GetNoticesTests
{
    private readonly NoticeStore store = new();

    [Fact, UnitCase("FN-043-05", "UTCID19", "N", Pre = "Sent notice to 3 members, 2 read", Input = "list notices",
        Return = "Recipient count 3, read count 2, reminder allowed")]
    public async Task FN043_05_UTCID19_ListShowsReadStatistics()
    {
        store.Seed(NoticeData.Notice(), NoticeStatus.SENT, NoticeData.Owner(1), NoticeData.Owner(2), NoticeData.Owner(3));
        foreach (var recipient in store.Recipients.Take(2))
            NoticeRecipientRules.MarkRead(recipient, TestData.Now);

        var page = await new GetNoticesQueryHandler(store, new TestAccess(), new TestClock()).Handle(new(TestData.Tenant), default);

        var view = Assert.Single(page.Items);
        Assert.Equal((3, 2, (string?)null), (view.RecipientCount, view.ReadCount, view.ReminderBlockedBy));
    }

    [Fact, UnitCase("FN-043-05", "UTCID20", "B", Pre = "3 recipients, 1 read; company names unavailable", Input = "recipients, unread only",
        Return = "2 unread recipients listed without names")]
    public async Task FN043_05_UTCID20_UnreadListSurvivesMissingNames()
    {
        var notice = store.Seed(NoticeData.Notice(), NoticeStatus.SENT, NoticeData.Owner(1), NoticeData.Owner(2), NoticeData.Owner(3));
        NoticeRecipientRules.MarkRead(store.Recipients[0], TestData.Now);

        var page = await new GetNoticeRecipientsQueryHandler(store, store, new UnavailableNames(), new TestAccess())
            .Handle(new(TestData.Tenant, notice.NoticeId, UnreadOnly: true), default);

        Assert.Equal(2, page.TotalCount);
        Assert.All(page.Items, x => Assert.Null(x.CompanyName));
    }

    private sealed class UnavailableNames : IParticipantDirectory
    {
        public Task<IReadOnlyList<ParticipantName>> ReadAsync(Guid tenant, Guid[] memberships, Guid[] companies, CancellationToken ct) =>
            Task.FromException<IReadOnlyList<ParticipantName>>(new ExternalDependencyUnavailableException());
    }
}
