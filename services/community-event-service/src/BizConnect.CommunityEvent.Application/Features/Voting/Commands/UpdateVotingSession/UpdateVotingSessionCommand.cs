using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.UpdateVotingSession;
public sealed record UpdateVotingSessionCommand(Guid Tenant, Guid Id, VotingWriteRequest Request) : ICommand<VotingDto>;
