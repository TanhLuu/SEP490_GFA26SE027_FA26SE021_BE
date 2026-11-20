using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchEventAnnouncement;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands.DispatchEventAnnouncement;

public sealed class DispatchEventAnnouncementCommandHandlerTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestClock clock = new();

    [Fact]
    public async Task DeliversToMemberOwnersOnce()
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

    [Fact]
    public async Task RetriesBrokerOutage()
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

    [Fact]
    public async Task RecipientsAreBatchedByOneThousand()
    {
        store.Messages.Add(EventAnnouncements.PublishedMessage(TestData.Event(EventStatus.PUBLISHED), TestData.Now));
        client.Owners = Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid()).ToArray();

        await new DispatchEventAnnouncementCommandHandler(store, client, clock).Handle(new(), default);

        Assert.Equal([1000, 1], client.Notifications.Select(n => n.Recipients.Length));
        Assert.NotEqual(client.Notifications[0].Id, client.Notifications[1].Id);
    }
}
