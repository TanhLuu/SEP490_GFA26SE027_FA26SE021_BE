using MediatR;

namespace BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Commands.RecordEventFeeRefund;
/// <summary>Community records, for the Association Admin, that a collected event fee was paid back outside BizConnect.</summary>
public sealed record RecordEventFeeRefundCommand(EventFeeRefundRequest Request) : IRequest<EventFeePaymentView>;
