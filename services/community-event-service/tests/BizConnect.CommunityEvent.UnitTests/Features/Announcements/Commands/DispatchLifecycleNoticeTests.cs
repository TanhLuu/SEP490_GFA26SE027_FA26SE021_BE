using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchLifecycleNotice;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands;

// FN-043-04 Deliver community announcements and lifecycle notices
public sealed class DispatchLifecycleNoticeTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    [Fact, UnitCase("FN-043-04", "UTCID06", "N", Pre = "Valid stored state", Input = "DispatchLifecycleNotice: delivers Registration Notice",
        Return = "Delivers Registration Notice", Exception = "None")]
    public async Task FN043_04_UTCID06_DeliversRegistrationNotice()
    {
        var notice = new CommunityLifecycleNotice(TestData.Tenant, Guid.NewGuid(), "EVENT_REGISTRATION", "Confirmed", "REGISTRATION_CONFIRMED", [TestData.Account], 1, Guid.NewGuid(), TestData.Now);
        var m = CommunityLifecycleMessages.Create(Guid.NewGuid(), notice, TestData.Now);
        store.Messages.Add(m);

        await new DispatchLifecycleNoticeCommandHandler(store, store, new ParticipantDirectory(), client, unit, clock).Handle(new(), default);

        Assert.Equal(TestData.Account, Assert.Single(Assert.Single(client.Notifications).Recipients));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }

    [Fact, UnitCase("FN-043-04", "UTCID07", "A", Pre = "Valid stored state", Input = "DispatchLifecycleNotice: retries Delivery Failure",
        Return = "Retries Delivery Failure", Exception = "None")]
    public async Task FN043_04_UTCID07_RetriesDeliveryFailure()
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
