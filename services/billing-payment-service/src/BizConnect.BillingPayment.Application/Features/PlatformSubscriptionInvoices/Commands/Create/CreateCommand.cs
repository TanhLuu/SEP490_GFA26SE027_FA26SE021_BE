using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Create;

public sealed record CreateCommand(
    PlatformSubscriptionInvoiceRequestV1 Request) : ICommand<MembershipFeeInvoiceOutcome>;
