using MediatR;

namespace BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Commands.RevokeEventFeeRefund;
/// <summary>Withdraws a refund statement recorded by mistake; the statement is kept as history.</summary>
public sealed record RevokeEventFeeRefundCommand(EventFeeRefundRevokeRequest Request) : IRequest<EventFeePaymentView>;
