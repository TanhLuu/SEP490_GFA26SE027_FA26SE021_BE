using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchLifecycleNotice;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands.DispatchLifecycleNotice;

public sealed class DispatchLifecycleNoticeCommandHandlerTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    [Fact]
    public async Task MissedStartNotifiesOrganizerOnceWhenAlsoAdmin()
    {
        var session = VotingData.Session(VotingSessionStatus.OPEN);
        session.CreatedByAccountId = TestData.Account;
        store.Messages.Add(CommunityLifecycleMessages.VotingMissedStart(session, TestData.Now));

        await new DispatchLifecycleNoticeCommandHandler(store, store, new ParticipantDirectory(), client, unit, clock, new SurveyStore()).Handle(new(), default);

        Assert.Equal(TestData.Account, Assert.Single(Assert.Single(client.Notifications).Recipients));
    }

    [Fact]
    public async Task DeliversRegistrationNotice()
    {
        var notice = new CommunityLifecycleNotice(TestData.Tenant, Guid.NewGuid(), "EVENT_REGISTRATION", "Confirmed", "REGISTRATION_CONFIRMED", [TestData.Account], 1, Guid.NewGuid(), TestData.Now);
        var m = CommunityLifecycleMessages.Create(Guid.NewGuid(), notice, TestData.Now);
        store.Messages.Add(m);

        await new DispatchLifecycleNoticeCommandHandler(store, store, new ParticipantDirectory(), client, unit, clock, new SurveyStore()).Handle(new(), default);

        Assert.Equal(TestData.Account, Assert.Single(Assert.Single(client.Notifications).Recipients));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }

    [Fact]
    public async Task VotingReminderPagesAfterTheLastMemberNotified()
    {
        var session = VotingData.Session(VotingSessionStatus.OPEN);
        session.ClosesAt = TestData.Now.AddDays(1);
        store.Voting.Add(session);
        store.Members = Enumerable.Range(0, 150).Select(_ => Guid.NewGuid()).ToArray();
        var reminder = CommunityLifecycleMessages.VotingReminder(session.TenantId, session.VotingSessionId, session.Title, session.ClosesAt, TestData.Now);
        store.Messages.Add(reminder);

        await new DispatchLifecycleNoticeCommandHandler(store, store, new ParticipantDirectory(), client, unit, clock, new SurveyStore()).Handle(new(), default);

        // Members who vote while the first page is sent must not shift the second page.
        var next = System.Text.Json.JsonSerializer.Deserialize<CommunityLifecycleNotice>(Assert.Single(unit.Messages).Payload)!;
        Assert.Equal((2, store.Members.Order().ElementAt(99)), (next.Page, next.After!.Value));
    }

    [Fact]
    public async Task RetriesDeliveryFailure()
    {
        var notice = new CommunityLifecycleNotice(TestData.Tenant, Guid.NewGuid(), "EVENT_REGISTRATION", "Confirmed", "REGISTRATION_CONFIRMED", [TestData.Account], 1, Guid.NewGuid(), TestData.Now);
        var m = CommunityLifecycleMessages.Create(Guid.NewGuid(), notice, TestData.Now);
        store.Messages.Add(m);
        client.Failure = new ExternalDependencyUnavailableException();

        await new DispatchLifecycleNoticeCommandHandler(store, store, new ParticipantDirectory(), client, unit, clock, new SurveyStore()).Handle(new(), default);

        Assert.Equal(OutboxStatus.FAILED, m.Status);
        Assert.Equal("COMMUNITY_LIFECYCLE_DELIVERY_UNAVAILABLE", m.LastError);
        Assert.True(m.NextAttemptAt > TestData.Now);
    }
}
