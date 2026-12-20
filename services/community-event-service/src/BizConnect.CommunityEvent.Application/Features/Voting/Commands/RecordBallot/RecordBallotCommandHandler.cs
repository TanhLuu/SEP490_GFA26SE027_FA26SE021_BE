using BizConnect.CommunityEvent.Domain.Rules;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.RecordBallot;
public sealed class RecordBallotCommandHandler(IVotingBallotStore ballots) : IRequestHandler<RecordBallotCommand, bool>
{
    public async Task<bool> Handle(RecordBallotCommand request, CancellationToken ct)
    {
        var eligibility = await ballots.EligibilityAsync(request.Session.VotingSessionId, request.MembershipId, ct) ?? throw new ForbiddenException(VotingCodes.NotEligible);
        var ballot = BallotRules.Create(request.Session, request.OptionId, request.Now);
        if (!await ballots.TryMarkVotedAsync(eligibility, request.Now, ct))
            throw new ConflictException();
        ballots.AddBallot(ballot);
        return true;
    }
}
