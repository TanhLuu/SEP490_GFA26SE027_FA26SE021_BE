namespace BizConnect.CommunityEvent.Domain.Voting;
public sealed class Ballot
{
    public Guid BallotId { get; set; }
    public Guid VotingSessionId { get; set; }
    public Guid VotingOptionId { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
}
