namespace BizConnect.CommunityEvent.Domain.Voting;
public sealed class VoteParticipation
{
    public Guid VoteParticipationId { get; set; }
    public Guid VoteEligibilityId { get; set; }
    public bool HasVoted { get; set; }
    public DateTimeOffset? VotedAt { get; set; }
}
