using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchLifecycleNotice;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands;

// FN-048-01 View and register for events
public sealed class DispatchLifecycleNoticeTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    [Fact, UnitCase("FN-048-01", "UTCID11", "N", Pre = "Registration-confirmed notice queued for one account", Input = "Dispatch lifecycle notice",
        Return = "Account notified; notice PUBLISHED", Exception = "None")]
    public async Task FN048_01_UTCID11_DeliversRegistrationNotice()
    {
        var notice = new CommunityLifecycleNotice(TestData.Tenant, Guid.NewGuid(), "EVENT_REGISTRATION", "Confirmed", "REGISTRATION_CONFIRMED", [TestData.Account], 1, Guid.NewGuid(), TestData.Now);
        var m = CommunityLifecycleMessages.Create(Guid.NewGuid(), notice, TestData.Now);
        store.Messages.Add(m);

        await new DispatchLifecycleNoticeCommandHandler(store, store, new ParticipantDirectory(), client, unit, clock).Handle(new(), default);

        Assert.Equal(TestData.Account, Assert.Single(Assert.Single(client.Notifications).Recipients));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }

    [Fact, UnitCase("FN-048-01", "UTCID27", "A", Pre = "Lifecycle notice queued; notification service unavailable", Input = "Dispatch lifecycle notice",
        Return = "Notice FAILED with COMMUNITY_LIFECYCLE_DELIVERY_UNAVAILABLE; retry scheduled", Exception = "None")]
    public async Task FN048_01_UTCID27_RetriesDeliveryFailure()
    {
        var notice = new CommunityLifecycleNotice(TestData.Tenant, Guid.NewGuid(), "EVENT_REGISTRATION", "Confirmed", "REGISTRATION_CONFIRMED", [TestData.Account], 1, Guid.NewGuid(), TestData.Now);
        var m = CommunityLifecycleMessages.Create(Guid.NewGuid(), notice, TestData.Now);
        store.Messages.Add(m);
        client.Failure = new ExternalDependencyUnavailableException();

        await new DispatchLifecycleNoticeCommandHandler(store, store, new ParticipantDirectory(), client, unit, clock).Handle(new(), default);

        Assert.Equal(OutboxStatus.FAILED, m.Status);
        Assert.Equal("COMMUNITY_LIFECYCLE_DELIVERY_UNAVAILABLE", m.LastError);
        Assert.True(m.NextAttemptAt > TestData.Now);
    }
}
