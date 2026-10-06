using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Queries.PlatformSource;

public sealed record PlatformSourceQuery(
    Guid Source,
    Guid Tenant) : IQuery<InvoiceDetail>;
