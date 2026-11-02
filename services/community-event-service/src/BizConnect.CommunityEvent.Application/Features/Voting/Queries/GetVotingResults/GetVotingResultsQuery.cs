using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingResults;
public sealed record GetVotingResultsQuery(Guid Tenant, Guid Id) : IQuery<VotingResults>;
