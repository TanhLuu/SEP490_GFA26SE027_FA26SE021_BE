using BizConnect.BillingPayment.Application.Features.PaymentAdministration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PaymentAdministration.Queries.PaymentAdministrationTransactions;
public sealed record PaymentAdministrationTransactionsQuery(PaymentReportQuery query) : IRequest<Page<TransactionLogRow>>;
