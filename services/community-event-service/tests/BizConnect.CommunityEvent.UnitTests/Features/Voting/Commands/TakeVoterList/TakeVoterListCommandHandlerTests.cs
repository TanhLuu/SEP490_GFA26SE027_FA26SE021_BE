using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.TakeVoterList;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.UnitTests.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.TakeVoterList;

/// <summary>A session can freeze its eligible voters only once after the scheduled opening.</summary>
[Trait("Scope", "Core")]
public sealed class TakeVoterListCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private sealed class FailingDirectory(Exception error) : IVotingEligibilityProvider
    {
        public int Calls { get; private set; }
        public Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct)
        {
            Calls++;
            return Task.FromException<IReadOnlyList<Guid>>(error);
        }
    }

    private Task<VotingDto> Take(Guid id, IVotingEligibilityProvider? directory = null) =>
        new TakeVoterListCommandHandler(store, directory ?? boundary, clock, access, boundary, unit, new ActiveAssociation(), NullLogger<TakeVoterListCommandHandler>.Instance).Handle(new(TestData.Tenant, id), default);

    /// <summary>Opened ahead of its start; <paramref name="started"/> moves the clock to the start time.</summary>
    private VotingSession ScheduledSession(bool started = true)
    {
        var s = VotingSessionRules.Create(TestData.Tenant, TestData.Account,
            (VotingData.Request() with { OpensAt = TestData.Now.AddHours(1), ClosesAt = TestData.Now.AddHours(3) }).Configuration(), TestData.Now.AddDays(-1));
        VotingSessionRules.Open(s, null, TestData.Now);
        store.Seed(s, snapshot: false);
        clock.Now = started ? s.OpensAt.AddMinutes(2) : TestData.Now;
        return s;
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task OrganizerTakesTheListOfAStartedSessionAndVotersAreNotifiedOnce()
    {
        var s = ScheduledSession();

        var result = await Take(s.VotingSessionId);

        Assert.Equal((VotingPhase.VOTING, clock.Now), (result.Phase, result.EligibilitySnapshottedAt));
        Assert.Equal(TestData.Membership, Assert.Single(store.Eligibility).MembershipId);
        Assert.Contains("VOTING_OPENED", Assert.Single(unit.Messages).Payload);
        Assert.Equal((CommunityPermissions.VOTING_MANAGE), access.Calls.Single().Permission);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task BeforeTheStartTheListCannotBeTaken()
    {
        var s = ScheduledSession(started: false);

        var error = await Assert.ThrowsAsync<VotingStateException>(() => Take(s.VotingSessionId));

        Assert.Equal(VotingCodes.VoterListNotDue, error.Code);
        Assert.Empty(store.Eligibility);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ADirectoryFailureIsRecordedForOrganizersAndReported()
    {
        var s = ScheduledSession();
        var failure = new ExternalDependencyUnavailableException();

        var thrown = await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => Take(s.VotingSessionId, new FailingDirectory(failure)));

        Assert.Same(failure, thrown);
        var stored = store.Sessions.Single();
        Assert.Equal((1, clock.Now, "MEMBERSHIP_DIRECTORY_UNAVAILABLE", (DateTimeOffset?)null),
            (stored.EligibilitySnapshotFailures, stored.EligibilitySnapshotFailedAt, stored.EligibilitySnapshotError, stored.EligibilitySnapshottedAt));
        Assert.Empty(unit.Messages);
        var read = VotingDto.From(stored, clock.Now);
        Assert.Equal((VotingPhase.PREPARING, 1, "MEMBERSHIP_DIRECTORY_UNAVAILABLE"), (read.Phase, read.EligibilitySnapshotFailures, read.EligibilitySnapshotError));
    }
}
