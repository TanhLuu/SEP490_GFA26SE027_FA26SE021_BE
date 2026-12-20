using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands.AdvanceCommunityLifecycle;

public sealed class AdvanceCommunityLifecycleCommandHandlerTests
{
    private sealed record LogEntry(LogLevel Level, IReadOnlyDictionary<string, object?> Values, Exception? Exception);

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<LogEntry> Entries { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
                ? pairs.ToDictionary(pair => pair.Key, pair => pair.Value)
                : new Dictionary<string, object?> { ["{OriginalFormat}"] = formatter(state, exception) };
            Entries.Add(new(logLevel, values, exception));
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();
        public void Dispose() { }
    }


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

    private sealed class RetryDirectory : BizConnect.CommunityEvent.Application.Features.Voting.IVotingEligibilityProvider
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId,
            BizConnect.CommunityEvent.Application.Features.Voting.VotingEligibilityRequest request, CancellationToken ct)
        {
            Calls++;
            return Calls == 1
                ? Task.FromException<IReadOnlyList<Guid>>(new TimeoutException("membership directory timed out"))
                : Task.FromResult<IReadOnlyList<Guid>>([TestData.Membership]);
        }
    }
    private sealed class FailingDirectory(Exception error)
        : BizConnect.CommunityEvent.Application.Features.Voting.IVotingEligibilityProvider
    {
        public Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId,
            BizConnect.CommunityEvent.Application.Features.Voting.VotingEligibilityRequest request, CancellationToken ct) =>
            Task.FromException<IReadOnlyList<Guid>>(error);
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
            NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new SlowDirectory(clock, session.ClosesAt), new VotingBoundary());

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

        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary(), new VotingBoundary());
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
        voting.Seed(s, snapshot: false);
        store.DueVoting.Add(new(TestData.Tenant, s.VotingSessionId));
        var outbox = new TestUnit();
        var start = new TestClock { Now = s.OpensAt };
        var logger = new RecordingLogger<AdvanceCommunityLifecycleCommandHandler>();

        await new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, start, logger, new VotingBoundary(), new VotingBoundary()).Handle(new(), default);

        Assert.Equal((VotingSessionStatus.OPEN, s.OpensAt), (voting.Sessions[0].Status, voting.Sessions[0].EligibilitySnapshottedAt));
        Assert.Contains("VOTING_OPENED", Assert.Single(outbox.Messages).Payload);
        var success = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Information && entry.Values.ContainsKey("EligibleMembershipCount"));
        Assert.Equal(TestData.Tenant, success.Values["TenantId"]);
        Assert.Equal(s.VotingSessionId, success.Values["VotingSessionId"]);
        Assert.Equal("voting_eligibility_snapshot", success.Values["Phase"]);
        Assert.Equal(1, success.Values["EligibleMembershipCount"]);
        Assert.True((long)success.Values["ElapsedMilliseconds"]! >= 0);
    }

    [Fact]
    public async Task SnapshotCapacityFailureLogsTenantSessionPhaseTimingAndErrorCodeAndLeavesSessionOpen()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var session = VotingData.Session(VotingSessionStatus.OPEN);
        session.EligibilitySnapshottedAt = null;
        var clock = new TestClock { Now = session.OpensAt };
        voting.Seed(session);
        store.DueVoting.Add(new(TestData.Tenant, session.VotingSessionId));
        var logger = new RecordingLogger<AdvanceCommunityLifecycleCommandHandler>();
        var failure = new VotingEligibilityCapacityExceededException();
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, new TestUnit(), store, clock, logger, new FailingDirectory(failure), new VotingBoundary());

        await handler.Handle(new(), default);

        Assert.Equal(VotingSessionStatus.OPEN, voting.Sessions.Single().Status);
        Assert.Null(voting.Sessions.Single().EligibilitySnapshottedAt);
        var warning = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Same(failure, warning.Exception);
        Assert.Equal(TestData.Tenant, warning.Values["TenantId"]);
        Assert.Equal(session.VotingSessionId, warning.Values["VotingSessionId"]);
        Assert.Equal("voting_eligibility_snapshot", warning.Values["Phase"]);
        Assert.Equal(nameof(VotingEligibilityCapacityExceededException), warning.Values["ErrorType"]);
        Assert.Equal(VotingEligibilityCapacityExceededException.ErrorCode, warning.Values["ErrorCode"]);
        Assert.True((long)warning.Values["ElapsedMilliseconds"]! >= 0);
        var recorded = voting.Sessions.Single();
        Assert.Equal((1, session.OpensAt, "COMMUNITY_LOOKUP_TOO_LARGE"), (recorded.EligibilitySnapshotFailures, recorded.EligibilitySnapshotFailedAt, recorded.EligibilitySnapshotError));
    }

    [Fact]
    public async Task SnapshotFailureIsRetriedAndCanSucceedOnTheNextSweep()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var session = VotingData.Session(VotingSessionStatus.OPEN);
        session.EligibilitySnapshottedAt = null;
        var clock = new TestClock { Now = session.OpensAt };
        voting.Seed(session, snapshot: false);
        store.DueVoting.Add(new(TestData.Tenant, session.VotingSessionId));
        var directory = new RetryDirectory();
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, new TestUnit(), store, clock,
            NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, directory, new VotingBoundary());

        await handler.Handle(new(), default);
        Assert.Null(voting.Sessions.Single().EligibilitySnapshottedAt);
        Assert.Equal((1, "MEMBERSHIP_DIRECTORY_UNAVAILABLE"), (voting.Sessions.Single().EligibilitySnapshotFailures, voting.Sessions.Single().EligibilitySnapshotError));
        await handler.Handle(new(), default);

        Assert.Equal(2, directory.Calls);
        Assert.Equal(session.OpensAt, voting.Sessions.Single().EligibilitySnapshottedAt);
        Assert.Equal(TestData.Membership, Assert.Single(voting.Eligibility).MembershipId);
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

        await new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, late, NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary(), new VotingBoundary()).Handle(new(), default);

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
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, new VotingStore(), outbox, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary(), new VotingBoundary());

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
        var result = await new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary(), new VotingBoundary()).Handle(new(), default);

        Assert.Equal(1, result);
        Assert.Equal(VotingSessionStatus.OPEN, voting.Sessions[0].Status);
        Assert.Empty(outbox.Messages);
    }

    private static (MaintenanceStore Store, VotingStore Voting, VotingSession Session, TestClock Clock) StartedWithoutVoterList()
    {
        var store = new MaintenanceStore();
        var voting = new VotingStore();
        var session = VotingData.Session(VotingSessionStatus.OPEN);
        session.EligibilitySnapshottedAt = null;
        voting.Seed(session, snapshot: false);
        store.DueVoting.Add(new(TestData.Tenant, session.VotingSessionId));
        return (store, voting, session, new TestClock { Now = session.OpensAt });
    }

    [Fact]
    public async Task PackageWithoutVotingAtTheStart_TakesNoVoterListAndInvitesNobody()
    {
        var (store, voting, session, clock) = StartedWithoutVoterList();
        var outbox = new TestUnit();
        var directory = new RetryDirectory();
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, clock,
            NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, directory, new VotingBoundary { Enabled = false });

        await handler.Handle(new(), default);

        var recorded = voting.Sessions.Single();
        Assert.Equal((VotingSessionStatus.OPEN, (DateTimeOffset?)null), (recorded.Status, recorded.EligibilitySnapshottedAt));
        Assert.Equal((1, "VOTING_DISABLED"), (recorded.EligibilitySnapshotFailures, recorded.EligibilitySnapshotError));
        Assert.Equal(0, directory.Calls);
        Assert.Empty(voting.Eligibility);
        Assert.Empty(outbox.Messages);

        // Still without voting at the closing time: cancelled like any session that never got its voter list.
        clock.Now = session.ClosesAt;
        await handler.Handle(new(), default);
        Assert.Equal(VotingSessionStatus.CANCELLED, voting.Sessions.Single().Status);
        Assert.Empty(voting.Eligibility);
    }

    [Fact]
    public async Task UnansweredPlatform_IsRecordedApartFromTheMembershipDirectory()
    {
        var (store, voting, _, clock) = StartedWithoutVoterList();
        var directory = new RetryDirectory();
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, new TestUnit(), store, clock,
            NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, directory,
            new VotingBoundary { Failure = new ExternalDependencyUnavailableException() });

        await handler.Handle(new(), default);

        Assert.Equal(0, directory.Calls);
        Assert.Equal("VOTING_CAPABILITY_UNAVAILABLE", voting.Sessions.Single().EligibilitySnapshotError);
        Assert.Null(voting.Sessions.Single().EligibilitySnapshottedAt);
    }

    [Fact]
    public async Task VoterListThatFailsToSave_IsRecordedAsAFailureAndRetried()
    {
        var (store, voting, session, clock) = StartedWithoutVoterList();
        voting.FailNextSave = new InvalidOperationException("save failed");
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, new TestUnit(), store, clock,
            NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary(), new VotingBoundary());

        await handler.Handle(new(), default);

        var failed = voting.Sessions.Single();
        Assert.Null(failed.EligibilitySnapshottedAt);
        Assert.Empty(voting.Eligibility);
        Assert.Equal((1, "VOTER_LIST_FAILED"), (failed.EligibilitySnapshotFailures, failed.EligibilitySnapshotError));

        await handler.Handle(new(), default);
        Assert.Equal(session.OpensAt, voting.Sessions.Single().EligibilitySnapshottedAt);
        Assert.Single(voting.Eligibility);
    }
}
