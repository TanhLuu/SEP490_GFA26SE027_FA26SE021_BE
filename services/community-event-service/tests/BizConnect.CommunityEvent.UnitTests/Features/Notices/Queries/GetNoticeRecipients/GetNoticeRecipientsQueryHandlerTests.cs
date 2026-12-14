using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNoticeRecipients;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNotices;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Queries.GetNoticeRecipients;

public sealed class GetNoticeRecipientsQueryHandlerTests
{
    private readonly NoticeStore store = new();

    private sealed class UnavailableNames : IParticipantDirectory
    {
        public Task<IReadOnlyList<Guid>> AssociationAdminsAsync(Guid tenant, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([TestData.Account]);
        public Task<IReadOnlyList<ParticipantName>> ReadAsync(Guid tenant, Guid[] memberships, Guid[] companies, CancellationToken ct) =>
            Task.FromException<IReadOnlyList<ParticipantName>>(new ExternalDependencyUnavailableException());
    }

    [Fact]
    public async Task UnreadListSurvivesMissingNames()
    {
        var notice = store.Seed(NoticeData.Notice(), NoticeStatus.SENT, NoticeData.Owner(1), NoticeData.Owner(2), NoticeData.Owner(3));
        NoticeRecipientRules.MarkRead(store.Recipients[0], TestData.Now);

        var page = await new GetNoticeRecipientsQueryHandler(store, store, new UnavailableNames(), new TestAccess())
            .Handle(new(TestData.Tenant, notice.NoticeId, UnreadOnly: true), default);

        Assert.Equal(2, page.TotalCount);
        Assert.All(page.Items, x => Assert.Null(x.CompanyName));
    }
}
