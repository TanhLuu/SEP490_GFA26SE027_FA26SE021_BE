using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;
// Trusted integration ingress only; never mapped to a public controller.
public sealed record HandleEventFeePaymentFailedCommand(EventFeeNotice Notice) : ICommand;
