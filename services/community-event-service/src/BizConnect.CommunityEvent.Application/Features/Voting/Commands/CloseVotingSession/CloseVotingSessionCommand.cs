using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.CloseVotingSession;
public sealed record CloseVotingSessionCommand(Guid Tenant, Guid Id, string? Reason = null) : ICommand<VotingDto>;
