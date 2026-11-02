using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
public sealed record PromoteEventWaitlistCommand(Event Event) : IRequest<bool>, IInternalCommunityRequest;
