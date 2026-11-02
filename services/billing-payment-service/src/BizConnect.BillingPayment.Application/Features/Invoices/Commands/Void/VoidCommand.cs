using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Commands.Void;
public sealed record VoidCommand(Guid Tenant, Guid Id, InvoiceStatus Target, InvoiceAction Request) : ICommand<InvoiceResultV1>;
