using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class VoteParticipationRules
{
    // Vote submission uses the store's atomic false -> true transition.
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
