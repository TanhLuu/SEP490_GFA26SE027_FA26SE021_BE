using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using MediatR;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Cancel;
public sealed record CancelCommand(Guid Tenant, Guid Source, Guid Company, Guid InvoiceId, CancelPlatformPayment Request) : ICommand<PaymentCancellationView>;
public sealed class CancelCommandHandler(MediatR.IMediator mediator, TimeProvider clock, IBillingServiceActor caller) : IRequestHandler<CancelCommand, PaymentCancellationView>
{
    public Task<PaymentCancellationView> Handle(CancelCommand command, CancellationToken ct)
    {
        var tenant = command.Tenant;
        var source = command.Source;
        var company = command.Company;
        var invoiceId = command.InvoiceId;
        var request = command.Request;
        caller.MembershipCaller(tenant, "billing.membership-fee.cancel");
        BillingActor.Require(company != Guid.Empty, 400, "INVALID_COMPANY_ID");
        return mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelSource.PaymentCancelSourceCommand(tenant, source, invoiceId, request, company), ct);
    }
}
