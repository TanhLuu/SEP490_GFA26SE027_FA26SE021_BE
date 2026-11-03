using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Queries.Get;
public sealed record GetQuery(Guid Source, Guid Tenant) : IQuery<InvoiceDetail>;
