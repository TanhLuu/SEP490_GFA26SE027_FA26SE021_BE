using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Commands.Issue;

public sealed record IssueCommand(
    Guid Tenant,
    Guid Id,
    InvoiceStatus Target,
    InvoiceAction Request) : ICommand<InvoiceResultV1>;
