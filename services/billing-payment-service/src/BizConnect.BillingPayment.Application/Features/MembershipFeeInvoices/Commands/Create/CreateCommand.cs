using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Create;
public sealed record CreateCommand(MembershipFeeInvoiceRequestV1 Request) : ICommand<MembershipFeeInvoiceOutcome>;
