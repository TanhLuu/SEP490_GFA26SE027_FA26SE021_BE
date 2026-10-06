using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Create;

public sealed record CreateCommand(
    MembershipFeeInvoiceRequestV1 Request) : ICommand<MembershipFeeInvoiceOutcome>;
