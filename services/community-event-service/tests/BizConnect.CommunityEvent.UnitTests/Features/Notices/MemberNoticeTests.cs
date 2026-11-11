using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.RecordNoticeRead;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotice;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotices;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices;

// FN-044-03 Read association notices
public sealed class MemberNoticeTests
{
    private readonly NoticeStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestActor actor = new() { AccountId = NoticeData.Owner(1).AccountId, Role = "BUSINESS_OWNER" };

    private Task Read(Guid notice) =>
        new RecordNoticeReadCommandHandler(store, unit, actor, new TestClock()).Handle(new(TestData.Tenant, notice), default);

    [Fact, UnitCase("FN-044-03", "UTCID01", "N", Pre = "Member received a normal (read) and an important (unread) notice", Input = "list my notices",
        Return = "Unread important notice first")]
    public async Task FN044_03_UTCID01_UnreadImportantFirst()
    {
        var normal = store.Seed(NoticeData.Notice(), NoticeStatus.SENT, NoticeData.Owner(1));
        store.Recipients[0].ReadAt = TestData.Now;
        var important = store.Seed(NoticeData.Notice(NoticePriority.IMPORTANT), NoticeStatus.SENT, NoticeData.Owner(1));

        var page = await new GetMyNoticesQueryHandler(store, actor).Handle(new(TestData.Tenant), default);

        Assert.Equal([important.NoticeId, normal.NoticeId], page.Items.Select(x => x.NoticeId));
    }

    [Fact, UnitCase("FN-044-03", "UTCID02", "A", Pre = "Notice sent to another member only", Input = "open notice detail", Return = "No data",
        Exception = "NotFoundException")]
    public async Task FN044_03_UTCID02_OtherMembersNoticeIsHidden()
    {
        var notice = store.Seed(NoticeData.Notice(), NoticeStatus.SENT, NoticeData.Owner(2));

        await Assert.ThrowsAsync<NotFoundException>(() => new GetMyNoticeQueryHandler(store, actor).Handle(new(TestData.Tenant, notice.NoticeId), default));
    }
}
