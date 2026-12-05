using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Queries.EventFeePayments;
/// <summary>Invoice, collected amount and external refund of each registration of a cancelled paid event.</summary>
public sealed record EventFeePaymentsQuery(EventFeePaymentsRequest Request) : IQuery<IReadOnlyList<EventFeePaymentView>>;
