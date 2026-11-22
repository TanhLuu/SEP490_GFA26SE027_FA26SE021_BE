namespace BizConnect.CommunityEvent.Domain.Voting;
public sealed class VotingOption
{
    public Guid VotingOptionId { get; set; }
    public Guid VotingSessionId { get; set; }
    public string OptionText { get; set; } = null!;
    public int SortOrder { get; set; }
}
