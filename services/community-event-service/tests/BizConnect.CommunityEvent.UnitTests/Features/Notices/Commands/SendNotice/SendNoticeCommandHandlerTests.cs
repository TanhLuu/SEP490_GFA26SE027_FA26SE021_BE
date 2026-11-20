using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.SendNotice;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Commands.SendNotice;

public sealed class SendNoticeCommandHandlerTests
{
    private readonly NoticeStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();

    private Task<NoticeView> Send(NoticeWriteRequest request) =>
        new SendNoticeCommandHandler(store, unit, unit, access, new TestActor(), new TestClock()).Handle(new(TestData.Tenant, request), default);

    [Fact]
    public async Task RequiresContentPermission()
    {
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Send(new("Tiêu đề", "Nội dung", NoticePriority.NORMAL, NoticeAudienceType.ALL_MEMBERS)));

        Assert.Equal((0, 0), (unit.Saves, unit.Messages.Count));
    }
}
