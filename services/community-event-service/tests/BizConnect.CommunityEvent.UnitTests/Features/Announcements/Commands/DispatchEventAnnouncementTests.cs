using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchEventAnnouncement;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands;

// FN-043-04 Deliver community announcements and lifecycle notices
public sealed class DispatchEventAnnouncementTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestClock clock = new();

    [Fact, UnitCase("FN-043-04", "UTCID04", "N", Pre = "Valid stored state", Input = "DispatchEventAnnouncement: delivers To Member Owners Once",
        Return = "Delivers To Member Owners Once", Exception = "None")]
    public async Task FN043_04_UTCID04_DeliversToMemberOwnersOnce()
    {
        var e = TestData.Event(EventStatus.PUBLISHED);
        var m = EventAnnouncements.PublishedMessage(e, TestData.Now);
        store.Messages.Add(m);
        var h = new DispatchEventAnnouncementCommandHandler(store, client, clock);

        Assert.True(await h.Handle(new(), default));
        Assert.False(await h.Handle(new(), default));
        Assert.Equal(TestData.Account, Assert.Single(Assert.Single(client.Notifications).Recipients));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }
}
