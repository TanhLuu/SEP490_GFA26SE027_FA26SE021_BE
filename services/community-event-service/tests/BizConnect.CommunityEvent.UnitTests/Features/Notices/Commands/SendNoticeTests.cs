using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.SendNotice;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Commands;

// FN-043-05 Send association notices and remind unread members
public sealed class SendNoticeTests
{
    private readonly NoticeStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();

    private Task<NoticeView> Send(NoticeWriteRequest request) =>
        new SendNoticeCommandHandler(store, unit, unit, access, new TestActor(), new TestClock()).Handle(new(TestData.Tenant, request), default);

    [Fact, UnitCase("FN-043-05", "UTCID08", "N", Pre = "Association manager with content permission", Input = "important notice to one package",
        Return = "Notice saved SENDING with first delivery step queued", Log = "Outbox CommunityNoticeSent page 1")]
    public async Task FN043_05_UTCID08_SavesNoticeAndQueuesFirstPage()
    {
        var package = Guid.NewGuid();

        var result = await Send(new("Hạn đóng hội phí", "Hạn chót 30/11.", NoticePriority.IMPORTANT, NoticeAudienceType.MEMBERSHIP_PACKAGE, [package]));

        Assert.Equal((NoticeStatus.SENDING, 1), (result.Status, unit.Saves));
        Assert.Equal((TestData.Tenant, CommunityPermissions.CONTENT_MANAGE), Assert.Single(access.Calls));
        var step = Assert.Single(unit.Messages);
        Assert.Equal(NoticeMessages.Sent, step.EventType);
        Assert.Equal(1, JsonDocument.Parse(step.Payload).RootElement.GetProperty("page").GetInt32());
    }

    [Fact, UnitCase("FN-043-05", "UTCID09", "A", Pre = "Caller without content permission", Input = "send a notice", Return = "Nothing saved or queued",
        Exception = "ForbiddenException")]
    public async Task FN043_05_UTCID09_RequiresContentPermission()
    {
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Send(new("Tiêu đề", "Nội dung", NoticePriority.NORMAL, NoticeAudienceType.ALL_MEMBERS)));

        Assert.Equal((0, 0), (unit.Saves, unit.Messages.Count));
    }
}
