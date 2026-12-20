using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.ResolveVotingMembership;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipation;
public sealed class GetVotingParticipationQueryHandler(ISender sender, IVotingStore repository, TimeProvider clock) : IRequestHandler<GetVotingParticipationQuery, VotingParticipationDto>
{
    public async Task<VotingParticipationDto> Handle(GetVotingParticipationQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var membership = await sender.Send(new ResolveVotingMembershipQuery(tenant, true), ct);
        var s = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        var participation = await repository.ParticipationAsync(id, membership, ct) ?? throw new ForbiddenException(VotingCodes.NotEligible);
        return new(id, s.Title, s.Status, true, participation.HasVoted, s.OpensAt, s.ClosesAt, VotingDto.OptionsFor(s), s.Description, s.DecisionRule, s.ThresholdPercent, s.MinimumTurnoutPercent, s.CancellationReason, s.CloseReason, s.ResultVisibility, s.PublishedAt, s.ClosedAt)
        {
            Phase = VotingSessionRules.Phase(s, clock.GetUtcNow())
        };
    }
}
