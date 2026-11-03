using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Queries.BySource;
public sealed record BySourceQuery(Guid Source, Guid Tenant) : IQuery<InvoiceDetail>;
