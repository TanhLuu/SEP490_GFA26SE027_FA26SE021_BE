using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Queries.GetVotingParticipation;

public sealed record GetVotingParticipationQuery(Guid Tenant, Guid Id) : IRequest<VotingParticipationDto>;

public sealed class GetVotingParticipationQueryHandler(
    IVotingRepository repository,
    VotingAccess access) : IRequestHandler<GetVotingParticipationQuery, VotingParticipationDto>
{
    public async Task<VotingParticipationDto> Handle(GetVotingParticipationQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var membership = await access.ParticipantAsync(tenant, ct, historicalRead: true);
        var s = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        var participation = await repository.ParticipationAsync(id, membership, ct) ?? throw new ForbiddenException();
        return new(id, s.Title, s.Status, true, participation.HasVoted, s.OpensAt, s.ClosesAt, VotingDto.OptionsFor(s), s.Description, s.DecisionRule, s.ThresholdPercent, s.MinimumTurnoutPercent);
    }
}
