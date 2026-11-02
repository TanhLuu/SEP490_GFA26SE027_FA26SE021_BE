using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeeInvoiceRejected;
// Trusted integration ingress only; never mapped to a public controller.
public sealed record HandleEventFeeInvoiceRejectedCommand(EventFeeNotice Notice) : ICommand;
