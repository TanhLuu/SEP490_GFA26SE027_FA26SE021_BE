using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Create;
public sealed record CreateCommand(PlatformSubscriptionInvoiceRequestV1 Request) : ICommand<MembershipFeeInvoiceOutcome>;
