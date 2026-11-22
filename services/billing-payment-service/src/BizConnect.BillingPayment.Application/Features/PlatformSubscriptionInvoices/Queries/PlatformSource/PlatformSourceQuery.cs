using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Queries.PlatformSource;
public sealed record PlatformSourceQuery(Guid Source, Guid Tenant) : IQuery<InvoiceDetail>;
