using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.Voting;
public sealed class VoteEligibility
{
    private VoteEligibility()
    {
    }

    public Guid VoteEligibilityId { get; private set; }
    public Guid VotingSessionId { get; private set; }
    public Guid MembershipId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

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
