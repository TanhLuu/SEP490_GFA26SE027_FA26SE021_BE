using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingSession;
public sealed record GetVotingSessionQuery(Guid Tenant, Guid Id) : IQuery<VotingDto>;
