using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingSessions;
public sealed record GetVotingSessionsQuery(Guid Tenant, PageRequest Page, string? Status = null) : IQuery<PageResult<VotingSummary>>;
