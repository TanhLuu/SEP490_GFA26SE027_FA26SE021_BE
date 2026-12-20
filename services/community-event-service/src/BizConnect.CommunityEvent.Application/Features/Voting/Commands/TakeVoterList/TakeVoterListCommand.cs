using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.TakeVoterList;

/// <summary>An organizer takes the voter list of a started session now, instead of waiting for the lifecycle sweep to retry.</summary>
public sealed record TakeVoterListCommand(Guid Tenant, Guid Id) : ICommand<VotingDto>;
