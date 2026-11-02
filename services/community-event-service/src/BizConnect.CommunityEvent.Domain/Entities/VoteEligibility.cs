namespace BizConnect.CommunityEvent.Domain.Voting;
public sealed class VoteEligibility
{
    public Guid VoteEligibilityId { get; set; }
    public Guid VotingSessionId { get; set; }
    public Guid MembershipId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
