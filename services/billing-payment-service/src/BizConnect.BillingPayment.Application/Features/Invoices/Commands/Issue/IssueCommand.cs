using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Commands.Issue;
public sealed record IssueCommand(Guid Tenant, Guid Id, InvoiceStatus Target, InvoiceAction Request) : ICommand<InvoiceResultV1>;
