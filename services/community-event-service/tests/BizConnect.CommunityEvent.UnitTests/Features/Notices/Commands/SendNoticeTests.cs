using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.SendNotice;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Commands;

// FN-043-05 Send, remind and track association notices
public sealed class SendNoticeTests
{
    private readonly NoticeStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();

    private Task<NoticeView> Send(NoticeWriteRequest request) =>
        new SendNoticeCommandHandler(store, unit, unit, access, new TestActor(), new TestClock()).Handle(new(TestData.Tenant, request), default);

    [Fact, UnitCase("FN-043-05", "UTCID05", "A", Pre = "Caller without content permission", Input = "send a notice", Return = "Nothing saved or queued",
        Exception = "ForbiddenException")]
    public async Task FN043_05_UTCID05_RequiresContentPermission()
    {
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Send(new("Tiêu đề", "Nội dung", NoticePriority.NORMAL, NoticeAudienceType.ALL_MEMBERS)));

        Assert.Equal((0, 0), (unit.Saves, unit.Messages.Count));
    }
}
