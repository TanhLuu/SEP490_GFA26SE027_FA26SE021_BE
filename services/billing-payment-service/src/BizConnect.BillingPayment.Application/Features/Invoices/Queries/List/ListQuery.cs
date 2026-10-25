using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.List;

public sealed record ListQuery(
    InvoiceQuery Query) : IQuery<Page<InvoiceResultV1>>;
