using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.BySource;

public sealed record BySourceQuery(
    InvoiceSourceType Type,
    Guid Source,
    Guid? Tenant) : IQuery<InvoiceDetail>;
