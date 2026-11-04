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

    [Fact, UnitCase("FN-043-04", "UTCID05", "A", Pre = "Valid stored state", Input = "DispatchEventAnnouncement: retries Broker Outage",
        Return = "Retries Broker Outage", Exception = "None")]
    public async Task FN043_04_UTCID05_RetriesBrokerOutage()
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

    [Fact, UnitCase("FN-043-04", "UTCID11", "N", Pre = "No pending event announcement", Input = "DispatchEventAnnouncement tick",
        Return = "False; nothing delivered", Exception = "None")]
    public async Task FN043_04_UTCID11_EmptyOutboxReportsNoWork()
    {
        Assert.False(await new DispatchEventAnnouncementCommandHandler(store, client, clock).Handle(new(), default));
        Assert.Empty(client.Notifications);
    }

    [Fact, UnitCase("FN-043-04", "UTCID12", "N", Pre = "Pending announcement; association has no member owners", Input = "DispatchEventAnnouncement tick",
        Return = "Message PUBLISHED without notifications", Exception = "None")]
    public async Task FN043_04_UTCID12_NoRecipientsStillCompletesMessage()
    {
        var m = EventAnnouncements.PublishedMessage(TestData.Event(EventStatus.PUBLISHED), TestData.Now);
        store.Messages.Add(m);
        client.Owners = [];

        Assert.True(await new DispatchEventAnnouncementCommandHandler(store, client, clock).Handle(new(), default));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
        Assert.Empty(client.Notifications);
    }

    [Fact, UnitCase("FN-043-04", "UTCID13", "B", Pre = "Pending announcement; 1001 member owners", Input = "DispatchEventAnnouncement tick",
        Return = "Two batches (1000 + 1) with distinct batch ids", Exception = "None")]
    public async Task FN043_04_UTCID13_RecipientsAreBatchedByOneThousand()
    {
        store.Messages.Add(EventAnnouncements.PublishedMessage(TestData.Event(EventStatus.PUBLISHED), TestData.Now));
        client.Owners = Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid()).ToArray();

        await new DispatchEventAnnouncementCommandHandler(store, client, clock).Handle(new(), default);

        Assert.Equal([1000, 1], client.Notifications.Select(n => n.Recipients.Length));
        Assert.NotEqual(client.Notifications[0].Id, client.Notifications[1].Id);
    }

    [Fact, UnitCase("FN-043-04", "UTCID14", "A", Pre = "Pending announcement whose payload lost its event id", Input = "DispatchEventAnnouncement tick",
        Return = "Message FAILED with INVALID_EVENT_ANNOUNCEMENT; nothing sent", Exception = "None")]
    public async Task FN043_04_UTCID14_InvalidPayloadIsFailedWithoutDelivery()
    {
        var m = EventAnnouncements.PublishedMessage(TestData.Event(EventStatus.PUBLISHED), TestData.Now);
        m.Payload = "{}";
        store.Messages.Add(m);

        Assert.True(await new DispatchEventAnnouncementCommandHandler(store, client, clock).Handle(new(), default));
        Assert.Equal((OutboxStatus.FAILED, "INVALID_EVENT_ANNOUNCEMENT"), (m.Status, m.LastError));
        Assert.Empty(client.Notifications);
    }
}
