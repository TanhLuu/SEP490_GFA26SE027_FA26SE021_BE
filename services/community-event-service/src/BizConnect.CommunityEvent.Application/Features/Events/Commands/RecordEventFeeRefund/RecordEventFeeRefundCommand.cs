using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.RecordEventFeeRefund;
/// <summary>The Association Admin records that the fee of a cancelled event was paid back outside BizConnect.</summary>
public sealed record RecordEventFeeRefundCommand(Guid TenantId, Guid EventId, Guid RegistrationId, EventFeeRefundRequest Request) : IRequest<EventFeePayment>, Abstractions.Messaging.IAllowedWhileSuspended;
