using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.Voting;
public sealed class VoteParticipation
{
    private VoteParticipation()
    {
    }

    public Guid VoteParticipationId { get; private set; }
    public Guid VoteEligibilityId { get; private set; }
    public bool HasVoted { get; private set; }
    public DateTimeOffset? VotedAt { get; private set; }

    // Persistence owns the atomic false -> true transition; no unsafe in-memory vote setter.
    public static VoteParticipation Create(Guid eligibilityId)
    {
        if (eligibilityId == Guid.Empty)
            throw new ArgumentException("Eligibility is required.");
        return new()
        {
            VoteParticipationId = Guid.NewGuid(),
            VoteEligibilityId = eligibilityId
        };
    }
}
