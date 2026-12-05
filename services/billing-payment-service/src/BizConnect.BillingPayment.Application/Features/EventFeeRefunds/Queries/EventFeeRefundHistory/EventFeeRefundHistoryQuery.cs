using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Queries.EventFeeRefundHistory;
/// <summary>Every refund statement of the invoice of one registration, confirmed and withdrawn, newest first.</summary>
public sealed record EventFeeRefundHistoryQuery(EventFeeRefundHistoryRequest Request) : IQuery<IReadOnlyList<EventFeeRefundHistoryView>>;
