using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchEventAnnouncement;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands;

// FN-047-02 Publish, open and close registration
public sealed class DispatchEventAnnouncementTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestClock clock = new();

    [Fact, UnitCase("FN-047-02", "UTCID04", "N", Pre = "Event PUBLISHED; announcement queued", Input = "Dispatch twice",
        Return = "Member owner notified once; announcement PUBLISHED", Exception = "None")]
    public async Task FN047_02_UTCID04_DeliversToMemberOwnersOnce()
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

    [Fact, UnitCase("FN-047-02", "UTCID07", "A", Pre = "Event announcement queued; notification broker unavailable", Input = "Dispatch",
        Return = "Announcement FAILED with NOTIFICATION_BROKER_UNAVAILABLE; retry scheduled; nobody notified", Exception = "None")]
    public async Task FN047_02_UTCID07_RetriesBrokerOutage()
    {
        var m = EventAnnouncements.PublishedMessage(TestData.Event(EventStatus.PUBLISHED), TestData.Now);
        store.Messages.Add(m);
        client.Failure = new NotificationBrokerUnavailableException();

        await new DispatchEventAnnouncementCommandHandler(store, client, clock).Handle(new(), default);

        Assert.Equal(OutboxStatus.FAILED, m.Status);
        Assert.Equal("NOTIFICATION_BROKER_UNAVAILABLE", m.LastError);
        Assert.True(m.NextAttemptAt > TestData.Now);
        Assert.Empty(client.Notifications);
    }

    [Fact, UnitCase("FN-047-02", "UTCID08", "B", Pre = "Pending announcement; 1001 member owners", Input = "DispatchEventAnnouncement tick",
        Return = "Two batches (1000 + 1) with distinct batch ids", Exception = "None")]
    public async Task FN047_02_UTCID08_RecipientsAreBatchedByOneThousand()
    {
        store.Messages.Add(EventAnnouncements.PublishedMessage(TestData.Event(EventStatus.PUBLISHED), TestData.Now));
        client.Owners = Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid()).ToArray();

        await new DispatchEventAnnouncementCommandHandler(store, client, clock).Handle(new(), default);

        Assert.Equal([1000, 1], client.Notifications.Select(n => n.Recipients.Length));
        Assert.NotEqual(client.Notifications[0].Id, client.Notifications[1].Id);
    }

}
