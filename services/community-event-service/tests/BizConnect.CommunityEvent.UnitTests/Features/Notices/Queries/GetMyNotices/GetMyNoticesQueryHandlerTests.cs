using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.RecordNoticeRead;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotice;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotices;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Queries.GetMyNotices;

public sealed class GetMyNoticesQueryHandlerTests
{
    private readonly NoticeStore store = new();
    private readonly TestActor actor = new() { AccountId = NoticeData.Owner(1).AccountId, Role = "BUSINESS_OWNER" };

    [Fact]
    public async Task UnreadImportantFirst()
    {
        var normal = store.Seed(NoticeData.Notice(), NoticeStatus.SENT, NoticeData.Owner(1));
        store.Recipients[0].ReadAt = TestData.Now;
        var important = store.Seed(NoticeData.Notice(NoticePriority.IMPORTANT), NoticeStatus.SENT, NoticeData.Owner(1));

        var page = await new GetMyNoticesQueryHandler(store, actor).Handle(new(TestData.Tenant), default);

        Assert.Equal([important.NoticeId, normal.NoticeId], page.Items.Select(x => x.NoticeId));
    }
}
