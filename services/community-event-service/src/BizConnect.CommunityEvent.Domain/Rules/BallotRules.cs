using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class BallotRules
{
    public static Ballot Create(VotingSession session, Guid optionId, DateTimeOffset now)
    {
        VotingSessionRules.ValidateCast(session, optionId, now);
        return new()
        {
            BallotId = Guid.NewGuid(),
            VotingSessionId = session.VotingSessionId,
            VotingOptionId = optionId,
            SubmittedAt = now.ToUniversalTime()
        };
    }
}
