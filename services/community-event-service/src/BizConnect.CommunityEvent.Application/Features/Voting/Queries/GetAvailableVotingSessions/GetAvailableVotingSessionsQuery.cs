using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetAvailableVotingSessions;
public sealed record GetAvailableVotingSessionsQuery(Guid Tenant, PageRequest Page, string? View = null) : IQuery<PageResult<VotingSummary>>;
