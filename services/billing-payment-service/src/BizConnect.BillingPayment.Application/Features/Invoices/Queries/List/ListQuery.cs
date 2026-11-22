using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.List;
public sealed record ListQuery(InvoiceQuery Query) : IQuery<Page<InvoiceResultV1>>;
