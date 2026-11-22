using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.RecordNoticeRead;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Commands.RecordNoticeRead;

public sealed class RecordNoticeReadCommandHandlerTests
{
    private readonly NoticeStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    private Task Read(Guid notice) =>
        new RecordNoticeReadCommandHandler(store, unit, new TestActor(), clock).Handle(new(TestData.Tenant, notice), default);

    [Fact]
    public async Task FirstOpeningIsRecordedOnce()
    {
        var notice = store.Seed(NoticeData.Notice(), owners: new NoticeOwner(TestData.Company, TestData.Account));

        await Read(notice.NoticeId);
        clock.Now = TestData.Now.AddHours(1);
        await Read(notice.NoticeId);

        Assert.Equal(TestData.Now, Assert.Single(store.Recipients).ReadAt);
        Assert.Equal(1, unit.Saves);
    }

    [Fact]
    public Task NonRecipientGetsNotFound()
    {
        var notice = store.Seed(NoticeData.Notice(), owners: NoticeData.Owner(1));
        return Assert.ThrowsAsync<NotFoundException>(() => Read(notice.NoticeId));
    }
}
