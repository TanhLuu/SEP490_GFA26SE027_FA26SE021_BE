using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNotice;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Queries.GetNotice;

public sealed class GetNoticeQueryHandlerTests
{
    private readonly NoticeStore store = new();
    private readonly TestAccess access = new();

    private Task<NoticeView> Get(Guid notice) => new GetNoticeQueryHandler(store, access, new TestClock()).Handle(new(TestData.Tenant, notice), default);

    [Fact]
    public async Task ShowsReadCountOfRecipients()
    {
        var notice = store.Seed(NoticeData.Notice(), owners: [NoticeData.Owner(1), NoticeData.Owner(2), NoticeData.Owner(3)]);
        store.Recipients[0].ReadAt = TestData.Now;

        var view = await Get(notice.NoticeId);

        Assert.Equal((3, 1), (view.RecipientCount, view.ReadCount));
        Assert.Equal(CommunityPermissions.CONTENT_MANAGE, Assert.Single(access.Calls).Permission);
    }

    [Fact]
    public Task UnknownNoticeIsNotFound() => Assert.ThrowsAsync<NotFoundException>(() => Get(Guid.NewGuid()));

    [Fact]
    public Task MemberWithoutManagePermissionIsRefused()
    {
        access.Failure = new ForbiddenException();
        return Assert.ThrowsAsync<ForbiddenException>(() => Get(store.Seed(NoticeData.Notice()).NoticeId));
    }
}
