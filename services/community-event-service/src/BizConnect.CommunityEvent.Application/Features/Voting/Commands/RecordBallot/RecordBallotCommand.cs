using MediatR;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.RecordBallot;
public sealed record RecordBallotCommand(VotingSession Session, Guid MembershipId, Guid OptionId, DateTimeOffset Now) : IRequest<bool>, IInternalCommunityRequest;
