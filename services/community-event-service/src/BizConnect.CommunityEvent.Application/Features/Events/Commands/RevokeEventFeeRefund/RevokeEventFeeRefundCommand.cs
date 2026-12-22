using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.RevokeEventFeeRefund;
/// <summary>Withdraws a refund statement recorded by mistake; Billing keeps it as history.</summary>
public sealed record RevokeEventFeeRefundCommand(Guid TenantId, Guid EventId, Guid RegistrationId, EventFeeRefundRevokeRequest Request) : IRequest<EventFeePayment>, Abstractions.Messaging.IAllowedWhileSuspended;
