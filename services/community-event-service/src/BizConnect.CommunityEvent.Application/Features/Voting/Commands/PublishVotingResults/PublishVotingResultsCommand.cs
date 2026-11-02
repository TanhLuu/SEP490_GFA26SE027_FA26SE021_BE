using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.PublishVotingResults;
public sealed record PublishVotingResultsCommand(Guid Tenant, Guid Id) : ICommand<VotingDto>;
