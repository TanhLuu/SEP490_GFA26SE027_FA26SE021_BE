using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.Get;
public sealed record GetQuery(Guid Id, Guid? Tenant) : IQuery<InvoiceDetail>;
