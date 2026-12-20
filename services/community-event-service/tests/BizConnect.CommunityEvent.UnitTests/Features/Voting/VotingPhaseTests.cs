using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting;

public sealed class VotingPhaseTests
{
    private static readonly DateTimeOffset OpensAt = TestData.Now;

    [Theory]
    [InlineData(VotingSessionStatus.DRAFT, VotingPhase.DRAFT)]
    [InlineData(VotingSessionStatus.CLOSED, VotingPhase.CLOSED)]
    [InlineData(VotingSessionStatus.CANCELLED, VotingPhase.CANCELLED)]
    public void EndedAndDraftSessionsKeepTheirStatus(VotingSessionStatus status, VotingPhase expected) =>
        Assert.Equal(expected, VotingSessionRules.Phase(status, OpensAt, OpensAt, OpensAt.AddDays(10)));

    [Fact]
    public void OpenedAheadOfItsStartIsScheduled() =>
        Assert.Equal(VotingPhase.SCHEDULED, VotingSessionRules.Phase(VotingSessionStatus.OPEN, OpensAt, null, OpensAt.AddSeconds(-1)));

    [Fact]
    public void StartedWithoutAVoterListIsPreparing() =>
        Assert.Equal(VotingPhase.PREPARING, VotingSessionRules.Phase(VotingSessionStatus.OPEN, OpensAt, null, OpensAt));

    [Fact]
    public void StartedWithAVoterListIsVoting() =>
        Assert.Equal(VotingPhase.VOTING, VotingSessionRules.Phase(VotingSessionStatus.OPEN, OpensAt, OpensAt, OpensAt.AddMinutes(1)));

    [Fact]
    public void PastTheClosingTimeAnOpenSessionKeepsItsPhaseUntilTheSystemEndsIt()
    {
        var session = VotingData.Session(VotingSessionStatus.OPEN);
        var late = session.ClosesAt.AddMinutes(1);

        Assert.Equal(VotingPhase.VOTING, VotingSessionRules.Phase(session, late));
        session.EligibilitySnapshottedAt = null;
        Assert.Equal(VotingPhase.PREPARING, VotingSessionRules.Phase(session, late));
    }

    [Fact]
    public void FailuresAreRecordedOnlyWhileTheListIsMissing()
    {
        var session = VotingData.Session(VotingSessionStatus.OPEN);
        session.EligibilitySnapshottedAt = null;

        VotingSessionRules.RecordSnapshotFailure(session, "MEMBERSHIP_DIRECTORY_UNAVAILABLE", OpensAt);
        VotingSessionRules.RecordSnapshotFailure(session, "VOTER_LIST_FAILED", OpensAt.AddSeconds(15));
        Assert.Equal((2, OpensAt.AddSeconds(15), "VOTER_LIST_FAILED"),
            (session.EligibilitySnapshotFailures, session.EligibilitySnapshotFailedAt, session.EligibilitySnapshotError));

        session.EligibilitySnapshottedAt = OpensAt.AddSeconds(30);
        VotingSessionRules.RecordSnapshotFailure(session, "VOTER_LIST_FAILED", OpensAt.AddSeconds(45));
        Assert.Equal(2, session.EligibilitySnapshotFailures);
    }
}
