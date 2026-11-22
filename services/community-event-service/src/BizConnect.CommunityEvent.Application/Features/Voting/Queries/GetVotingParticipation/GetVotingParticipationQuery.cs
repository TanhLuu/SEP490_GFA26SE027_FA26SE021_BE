using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipation;
public sealed record GetVotingParticipationQuery(Guid Tenant, Guid Id) : IQuery<VotingParticipationDto>;
