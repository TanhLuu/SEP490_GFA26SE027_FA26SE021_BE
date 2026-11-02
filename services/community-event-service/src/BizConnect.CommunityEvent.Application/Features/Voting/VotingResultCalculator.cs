using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Application.Features.Voting;
public static class VotingResultCalculator
{
    public static VotingResults Calculate(VotingSession session, long eligible, IReadOnlyDictionary<Guid, long> counts)
    {
        var total = counts.Values.Sum();
        var options = VotingDto.OptionsFor(session).Select(o => new VotingOptionResult(o.VotingOptionId, o.OptionText, counts.GetValueOrDefault(o.VotingOptionId), total == 0 ? 0 : 100m * counts.GetValueOrDefault(o.VotingOptionId) / total)).ToArray();
        var required = session.MinimumTurnoutPercent is { } minimum ? (long)decimal.Ceiling(eligible * minimum / 100m) : 0;
        var quorum = session.MinimumTurnoutPercent is null || eligible > 0 && total >= required;
        VotingDecision? decision = null;
        if (quorum && session.DecisionRule != "NONE")
        {
            var max = options.Length == 0 ? 0 : options.Max(o => o.Count);
            var qualifying = options.Where(o => total > 0 && (session.DecisionRule switch
            {
                "HIGHEST_VOTES" => o.Count == max,
                "SIMPLE_MAJORITY" => o.Count * 100m > total * 50m,
                "SUPERMAJORITY_PERCENT" => o.Count * 100m >= total * session.ThresholdPercent!.Value,
                _ => false
            })).Select(o => o.VotingOptionId).ToArray();
            decision = new(session.DecisionRule, qualifying, session.DecisionRule == "HIGHEST_VOTES" && qualifying.Length > 1);
        }

        return new(session.VotingSessionId, eligible, total, eligible == 0 ? 0 : 100m * total / eligible, options, decision, session.MinimumTurnoutPercent, required, quorum, session.Status == VotingSessionStatus.CLOSED && quorum && total > 0);
    }
}
