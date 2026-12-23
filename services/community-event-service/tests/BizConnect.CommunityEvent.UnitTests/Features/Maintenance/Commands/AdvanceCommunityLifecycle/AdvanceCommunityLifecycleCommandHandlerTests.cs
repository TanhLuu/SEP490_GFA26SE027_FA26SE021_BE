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

/// <summary>Scheduled voting, cancellation and reminders must respect deadlines and recover from transient failures.</summary>
[Trait("Scope", "Core")]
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

    [Trait("Type", "B")]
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
            NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new SlowDirectory(clock, session.ClosesAt), new VotingBoundary(), new ActiveAssociation());

        await handler.Handle(new(), default);
        await handler.Handle(new(), default);

        Assert.Equal(VotingSessionStatus.CANCELLED, voting.Sessions.Single().Status);
        Assert.Null(voting.Sessions.Single().PublishedAt);
        Assert.Single(unit.Messages);
    }

    [Trait("Type", "A")]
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

        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, new TestClock(), NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary(), new VotingBoundary(), new ActiveAssociation());
        var result = await handler.Handle(new(), default);

        Assert.Equal(3, result);
        Assert.Equal(VotingSessionStatus.CLOSED, voting.Sessions[0].Status);
        Assert.Equal(new[] { first, second }, store.Run);
        Assert.Equal(TestData.Now, voting.Sessions[0].PublishedAt);
        await handler.Handle(new(), default);
        Assert.Contains("VOTING_RESULTS_PUBLISHED", Assert.Single(outbox.Messages).Payload);
    }

    [Trait("Type", "N")]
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

        await new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, start, logger, new VotingBoundary(), new VotingBoundary(), new ActiveAssociation()).Handle(new(), default);

        Assert.Equal((VotingSessionStatus.OPEN, s.OpensAt), (voting.Sessions[0].Status, voting.Sessions[0].EligibilitySnapshottedAt));
        Assert.Contains("VOTING_OPENED", Assert.Single(outbox.Messages).Payload);
        var success = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Information && entry.Values.ContainsKey("EligibleMembershipCount"));
        Assert.Equal(TestData.Tenant, success.Values["TenantId"]);
        Assert.Equal(s.VotingSessionId, success.Values["VotingSessionId"]);
        Assert.Equal("voting_eligibility_snapshot", success.Values["Phase"]);
        Assert.Equal(1, success.Values["EligibleMembershipCount"]);
        Assert.True((long)success.Values["ElapsedMilliseconds"]! >= 0);
    }
    [Trait("Type", "N")]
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

        await new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, late, NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, new VotingBoundary(), new VotingBoundary(), new ActiveAssociation()).Handle(new(), default);

        var session = voting.Sessions[0];
        Assert.Equal((VotingSessionStatus.CANCELLED, VotingSessionRules.MissedStartReason, (DateTimeOffset?)null), (session.Status, session.CancellationReason, session.EligibilitySnapshottedAt));
        Assert.Null(session.PublishedAt);
        Assert.Null(session.ClosedAt);
        Assert.Contains("VOTING_UPDATED", Assert.Single(outbox.Messages).Payload);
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

    [Trait("Type", "A")]
    [Fact]
    public async Task PackageWithoutVotingAtTheStart_TakesNoVoterListAndInvitesNobody()
    {
        var (store, voting, session, clock) = StartedWithoutVoterList();
        var outbox = new TestUnit();
        var directory = new RetryDirectory();
        var handler = new AdvanceCommunityLifecycleCommandHandler(store, voting, outbox, store, clock,
            NullLogger<AdvanceCommunityLifecycleCommandHandler>.Instance, directory, new VotingBoundary { Enabled = false }, new ActiveAssociation());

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
}
