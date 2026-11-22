using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipants;
public sealed record GetVotingParticipantsQuery(Guid Tenant, Guid Id, PageRequest Page, bool? HasVoted) : IQuery<PageResult<VotingParticipantView>>;
