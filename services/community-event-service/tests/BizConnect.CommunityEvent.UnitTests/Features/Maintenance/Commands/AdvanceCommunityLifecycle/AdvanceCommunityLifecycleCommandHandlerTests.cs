using BizConnect.CommunityEvent.Application.Features.Maintenance;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands.AdvanceCommunityLifecycle;

public sealed class AdvanceCommunityLifecycleCommandHandlerTests
{


    private sealed class SlowDirectory(TestClock clock, DateTimeOffset closesAt)
        : BizConnect.CommunityEvent.Application.Features.Voting.IVotingEligibilityProvider
    {
        public Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId,
            BizConnect.CommunityEvent.Application.Features.Voting.VotingEligibilityRequest request, CancellationToken ct)
        {
            clock.Now = closesAt;
            return Task.FromResult<IReadOnlyList<Guid>>([TestData.Membership]);
        }
    }

    [Fact]
    public async Task DirectoryFinishingAtDeadlineCannotProduceAResult()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var session = VotingData.Session(VotingSessionStatus.OPEN);
        session.EligibilitySnapshottedAt = null;
        var clock = new TestClock { Now = session.ClosesAt.AddSeconds(-1) };
        voting.Seed(session);
        store.DueVoting.Add(new(TestData.Tenant, session.VotingSessionId));
        var unit = new TestUnit();
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, unit, store, clock,
            NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new SlowDirectory(clock, session.ClosesAt));

        await handler.Handle(new(), default);
        await handler.Handle(new(), default);

        Assert.Equal(VotingSessionStatus.CANCELLED, voting.Sessions.Single().Status);
        Assert.Null(voting.Sessions.Single().PublishedAt);
        Assert.Single(unit.Messages);
    }

    [Fact]
    public async Task ClosesDueVotingAndContinuesAfterOneEventFailure()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var outbox = new TestUnit();
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        s.ClosesAt = TestData.Now;
        voting.Seed(s);
        store.DueVoting.Add(new(TestData.Tenant, s.VotingSessionId));
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        store.DueEvents.AddRange([new(TestData.Tenant, first), new(TestData.Tenant, second)]);
        store.FailedEvent = first;

        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary());
        var result = await handler.Handle(new(), default);

        Assert.Equal(3, result);
        Assert.Equal(VotingSessionStatus.CLOSED, voting.Sessions[0].Status);
        Assert.Equal(new[] { first, second }, store.Run);
        Assert.Equal(TestData.Now, voting.Sessions[0].PublishedAt);
        await handler.Handle(new(), default);
        Assert.Contains("VOTING_RESULTS_PUBLISHED", Assert.Single(outbox.Messages).Payload);
    }

    [Fact]
    public async Task ASessionOpenedAheadTakesItsVoterListAtTheStartTime()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var s = VotingSessionRules.Create(TestData.Tenant, TestData.Account, (VotingData.Request() with { OpensAt = TestData.Now.AddHours(1), ClosesAt = TestData.Now.AddHours(3) }).Configuration(), TestData.Now.AddDays(-1));
        Assert.Empty(VotingSessionRules.Open(s, [TestData.Membership], TestData.Now));
        Assert.Null(s.EligibilitySnapshottedAt);
        voting.Seed(s);
        store.DueVoting.Add(new(TestData.Tenant, s.VotingSessionId));
        var outbox = new TestUnit();
        var start = new TestClock { Now = s.OpensAt };

        await new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, start, NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary()).Handle(new(), default);

        Assert.Equal((VotingSessionStatus.OPEN, s.OpensAt), (voting.Sessions[0].Status, voting.Sessions[0].EligibilitySnapshottedAt));
        Assert.Contains("VOTING_OPENED", Assert.Single(outbox.Messages).Payload);
    }

    [Fact]
    public async Task ASessionThatMissedItsStartIsCancelledWithoutAResult()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var s = VotingSessionRules.Create(TestData.Tenant, TestData.Account, (VotingData.Request() with { OpensAt = TestData.Now.AddHours(1), ClosesAt = TestData.Now.AddHours(3) }).Configuration(), TestData.Now.AddDays(-1));
        VotingSessionRules.Open(s, [TestData.Membership], TestData.Now);
        voting.Seed(s);
        store.DueVoting.Add(new(TestData.Tenant, s.VotingSessionId));
        var outbox = new TestUnit();
        var late = new TestClock { Now = s.ClosesAt.AddMinutes(5) };

        await new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, late, NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary()).Handle(new(), default);

        var session = voting.Sessions[0];
        Assert.Equal((VotingSessionStatus.CANCELLED, VotingSessionRules.MissedStartReason, (DateTimeOffset?)null), (session.Status, session.CancellationReason, session.EligibilitySnapshottedAt));
        Assert.Null(session.PublishedAt);
        Assert.Null(session.ClosedAt);
        Assert.Contains("VOTING_UPDATED", Assert.Single(outbox.Messages).Payload);
    }

    [Fact]
    public async Task RemindersGoOutOnceAndAnEventWithoutRegistrantsSendsNothing()
    {
        var store = new MaintenanceStore();
        var outbox = new TestUnit();
        var meetup = new CommunityReminder("EVENT", TestData.Tenant, Guid.NewGuid(), "Gặp mặt", TestData.Now.AddHours(20), "Hội trường A");
        var empty = new CommunityReminder("EVENT", TestData.Tenant, Guid.NewGuid(), "Hội thảo", TestData.Now.AddHours(20));
        var ballot = new CommunityReminder("VOTING_SESSION", TestData.Tenant, Guid.NewGuid(), "Bầu ban chấp hành", TestData.Now.AddHours(10));
        store.DueReminders.AddRange([meetup, ballot]);
        store.Registrants = [TestData.Account];
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, new VotingStore(), outbox, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary());

        await handler.Handle(new(), default);
        store.Registrants = [];
        store.DueReminders.Add(empty);
        await handler.Handle(new(), default);

        Assert.Equal(3, store.Reminded.Count);
        Assert.Contains(System.Text.Json.JsonSerializer.Serialize("Nhắc lịch sự kiện").Trim('"'), store.Reminded[0].Notice!.Payload);
        Assert.Contains("\"PendingOnly\":true", store.Reminded[1].Notice!.Payload);
        Assert.Null(store.Reminded[2].Notice);
    }

    [Fact]
    public void AWindowShorterThanADayGetsNoReminder()
    {
        var closes = TestData.Now.AddHours(10);
        Assert.True(CommunityReminderRules.Due(null, TestData.Now.AddDays(-3), closes, TestData.Now));
        Assert.False(CommunityReminderRules.Due(null, TestData.Now.AddHours(-2), closes, TestData.Now));
        Assert.False(CommunityReminderRules.Due(TestData.Now.AddHours(-1), TestData.Now.AddDays(-3), closes, TestData.Now));
        Assert.False(CommunityReminderRules.Due(null, TestData.Now.AddDays(-3), TestData.Now.AddDays(2), TestData.Now));
    }

    [Fact]
    public async Task SessionNotYetDueStaysOpen()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        s.ClosesAt = TestData.Now.AddTicks(1);
        voting.Seed(s);
        store.DueVoting.Add(new(TestData.Tenant, s.VotingSessionId));

        var outbox = new TestUnit();
        var result = await new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary()).Handle(new(), default);

        Assert.Equal(1, result);
        Assert.Equal(VotingSessionStatus.OPEN, voting.Sessions[0].Status);
        Assert.Empty(outbox.Messages);
    }
}
