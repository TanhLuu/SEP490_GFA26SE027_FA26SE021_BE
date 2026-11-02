using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.Voting;
public sealed class Ballot
{
    private Ballot()
    {
    }

    public Guid BallotId { get; private set; }
    public Guid VotingSessionId { get; private set; }
    public Guid VotingOptionId { get; private set; }
    public DateTimeOffset SubmittedAt { get; private set; }

    public static Ballot Create(VotingSession session, Guid optionId, DateTimeOffset now)
    {
        session.ValidateCast(optionId, now);
        return new()
        {
            BallotId = Guid.NewGuid(),
            VotingSessionId = session.VotingSessionId,
            VotingOptionId = optionId,
            SubmittedAt = now.ToUniversalTime()
        };
    }
}
