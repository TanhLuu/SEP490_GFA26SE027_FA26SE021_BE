using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;

namespace BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Queries.BySource;

public sealed record BySourceQuery(
    Guid Source,
    Guid Tenant) : IQuery<InvoiceDetail>;
