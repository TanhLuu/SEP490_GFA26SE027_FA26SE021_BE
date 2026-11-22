using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.CreateVotingSession;
public sealed record CreateVotingSessionCommand(Guid Tenant, VotingWriteRequest Request) : ICommand<VotingDto>;
