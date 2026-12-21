using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.SendNotice;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Notices.Commands.SendNotice;

/// <summary>Sending validates the audience and schedules delivery to the intended recipients.</summary>
[Trait("Scope", "Core")]
public sealed class SendNoticeCommandHandlerTests
{
    private readonly NoticeStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();

    private Task<NoticeView> Send(NoticeWriteRequest request) =>
        new SendNoticeCommandHandler(store, unit, unit, access, new TestActor(), new TestClock()).Handle(new(TestData.Tenant, request), default);

    [Trait("Type", "A")]
    [Fact]
    public async Task RequiresContentPermission()
    {
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Send(new("Tiêu đề", "Nội dung", NoticePriority.NORMAL, NoticeAudienceType.ALL_MEMBERS)));

        Assert.Equal((0, 0), (unit.Saves, unit.Messages.Count));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task SavesNoticeAndQueuesFirstPageForTheSameTenant()
    {
        var result = await Send(new("News", "Details", NoticePriority.NORMAL, NoticeAudienceType.ALL_MEMBERS));

        var saved = Assert.Single(store.Notices);
        Assert.Equal(saved.NoticeId, result.NoticeId);
        using var payload = JsonDocument.Parse(Assert.Single(unit.Messages).Payload);
        Assert.Equal(saved.NoticeId, payload.RootElement.GetProperty("noticeId").GetGuid());
        Assert.Equal(TestData.Tenant, payload.RootElement.GetProperty("tenantId").GetGuid());
        Assert.Equal(1, payload.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(1, unit.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EmptyPackageSelectionCannotAccidentallyNotifyAllMembers()
    {
        var error = await Assert.ThrowsAsync<Domain.Exceptions.InputValidationException>(() =>
            Send(new("News", "Details", NoticePriority.NORMAL, NoticeAudienceType.MEMBERSHIP_PACKAGE, [])));

        Assert.Equal("NOTICE_AUDIENCE_INVALID", error.Code);
        Assert.Empty(store.Notices);
        Assert.Empty(unit.Messages);
        Assert.Equal(0, unit.Saves);
    }
}
