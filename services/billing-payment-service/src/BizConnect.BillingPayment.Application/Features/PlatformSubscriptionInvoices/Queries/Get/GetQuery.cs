using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Queries.Get;

public sealed record GetQuery(
    Guid Source,
    Guid Tenant) : IQuery<InvoiceDetail>;
