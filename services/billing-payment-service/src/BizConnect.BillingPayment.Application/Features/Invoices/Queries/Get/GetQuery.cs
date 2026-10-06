using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.Get;

public sealed record GetQuery(
    Guid Id,
    Guid? Tenant) : IQuery<InvoiceDetail>;
