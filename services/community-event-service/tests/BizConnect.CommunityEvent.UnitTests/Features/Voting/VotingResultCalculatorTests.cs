using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Voting;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting;

// FN-046-03 View aggregated results
public sealed class VotingResultCalculatorTests
{

    [Fact, UnitCase("FN-046-03", "UTCID02", "B", Pre = "Valid stored state", Input = "VotingResultCalculator: requires Quorum Before Recognizing Decision",
        Return = "Requires Quorum Before Recognizing Decision", Exception = "None")]
    public void FN046_03_UTCID02_RequiresQuorumBeforeRecognizingDecision()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        var id = s.Options.First().VotingOptionId;
        var result = VotingResultCalculator.Calculate(s, 10, new Dictionary<Guid, long> { [id] = 4 });

        Assert.Equal(5, result.RequiredVotes);
        Assert.False(result.QuorumReached);
        Assert.False(result.Recognized);
        Assert.Null(result.Decision);
    }

    [Fact, UnitCase("FN-046-03", "UTCID03", "B", Pre = "Valid stored state", Input = "VotingResultCalculator: excludes Exact Half From Simple Majority",
        Return = "Excludes Exact Half From Simple Majority", Exception = "None")]
    public void FN046_03_UTCID03_ExcludesExactHalfFromSimpleMajority()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        var options = s.Options.ToArray();
        var result = VotingResultCalculator.Calculate(s, 2, new Dictionary<Guid, long> { [options[0].VotingOptionId] = 1, [options[1].VotingOptionId] = 1 });

        Assert.True(result.QuorumReached);
        Assert.Empty(result.Decision!.QualifyingOptionIds);
    }
}
