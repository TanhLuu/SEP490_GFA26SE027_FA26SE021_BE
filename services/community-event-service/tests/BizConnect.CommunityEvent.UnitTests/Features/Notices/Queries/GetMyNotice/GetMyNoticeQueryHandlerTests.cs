using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.RecordNoticeRead;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotice;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotices;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Queries.GetMyNotice;

public sealed class GetMyNoticeQueryHandlerTests
{
    private readonly NoticeStore store = new();
    private readonly TestActor actor = new() { AccountId = NoticeData.Owner(1).AccountId, Role = "BUSINESS_OWNER" };

    [Fact]
    public async Task OtherMembersNoticeIsHidden()
    {
        var notice = store.Seed(NoticeData.Notice(), NoticeStatus.SENT, NoticeData.Owner(2));

        await Assert.ThrowsAsync<NotFoundException>(() => new GetMyNoticeQueryHandler(store, actor).Handle(new(TestData.Tenant, notice.NoticeId), default));
    }
}
