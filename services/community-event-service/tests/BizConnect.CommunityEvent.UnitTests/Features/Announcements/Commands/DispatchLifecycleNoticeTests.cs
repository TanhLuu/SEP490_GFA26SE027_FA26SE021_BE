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

    [Fact, UnitCase("FN-043-04", "UTCID05", "N", Pre = "Valid stored state", Input = "DispatchLifecycleNotice: delivers Registration Notice",
        Return = "Delivers Registration Notice", Exception = "None")]
    public async Task FN043_04_UTCID05_DeliversRegistrationNotice()
    {
        var notice = new CommunityLifecycleNotice(TestData.Tenant, Guid.NewGuid(), "EVENT_REGISTRATION", "Confirmed", "REGISTRATION_CONFIRMED", [TestData.Account], 1, Guid.NewGuid(), TestData.Now);
        var m = CommunityLifecycleMessages.Create(Guid.NewGuid(), notice, TestData.Now);
        store.Messages.Add(m);

        await new DispatchLifecycleNoticeCommandHandler(store, store, new ParticipantDirectory(), client, unit, clock).Handle(new(), default);

        Assert.Equal(TestData.Account, Assert.Single(Assert.Single(client.Notifications).Recipients));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }
}
