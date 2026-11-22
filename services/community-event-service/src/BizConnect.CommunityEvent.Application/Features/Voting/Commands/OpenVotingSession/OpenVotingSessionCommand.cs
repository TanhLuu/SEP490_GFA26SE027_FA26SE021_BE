using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using System.Text.Json;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.OpenVotingSession;
public sealed record OpenVotingSessionCommand(Guid Tenant, Guid Id, VotingEligibilityRequest Request) : ICommand<VotingDto>;
