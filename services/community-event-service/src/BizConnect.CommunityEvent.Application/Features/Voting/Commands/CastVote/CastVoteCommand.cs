using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.CastVote;
public sealed record CastVoteCommand(Guid Tenant, Guid Id, CastVoteRequest Request) : ICommand<VoteReceipt>;
