using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.ResolveVotingMembership;
public sealed record ResolveVotingMembershipQuery(Guid TenantId, bool HistoricalRead = false) : IRequest<Guid>, IInternalCommunityRequest;
