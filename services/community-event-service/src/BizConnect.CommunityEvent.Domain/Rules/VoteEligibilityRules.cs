using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class VoteEligibilityRules
{
    public static VoteEligibility Create(Guid sessionId, Guid membershipId, DateTimeOffset now)
    {
        if (sessionId == Guid.Empty || membershipId == Guid.Empty)
            throw new ArgumentException("Valid identifiers are required.");
        return new()
        {
            VoteEligibilityId = Guid.NewGuid(),
            VotingSessionId = sessionId,
            MembershipId = membershipId,
            CreatedAt = now.ToUniversalTime()
        };
    }
}
