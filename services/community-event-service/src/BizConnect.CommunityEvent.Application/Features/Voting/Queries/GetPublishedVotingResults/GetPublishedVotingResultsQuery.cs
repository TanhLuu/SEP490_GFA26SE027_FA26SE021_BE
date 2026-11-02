using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetPublishedVotingResults;
public sealed record GetPublishedVotingResultsQuery(Guid Tenant, Guid Id) : IQuery<VotingResults>;
