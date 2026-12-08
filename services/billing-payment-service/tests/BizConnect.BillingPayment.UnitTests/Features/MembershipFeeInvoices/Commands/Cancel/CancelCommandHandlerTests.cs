using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Cancel;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.MembershipFeeInvoices.Commands.Cancel;

public sealed class CancelCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<PaymentCancellationView> Cancel(Invoice invoice, Guid? company = null, BillingServiceActor? caller = null) =>
        new CancelCommandHandler(_w.Cancellation(null), caller ?? Services.Caller("company-membership-service", _w.Tenant, "billing.membership-fee.cancel"))
            .Handle(new(_w.Tenant, invoice.SourceId, company ?? _w.Company, invoice.InvoiceId, new(Guid.NewGuid(), "Doanh nghiệp rút đơn")), default);

    [Fact]
    public async Task UnpaidInvoiceIsVoided()
    {
        var invoice = _w.MemberInvoice();

        var result = await Cancel(invoice);

        Assert.Equal(InvoiceStatus.VOID, result.Status);
        Assert.Equal("Doanh nghiệp rút đơn", Assert.Single(_w.Ledger.History).Reason);
    }

    [Fact]
    public Task PaidInvoiceCannotBeCancelled() =>
        Expect.Failure(() => Cancel(_w.MemberInvoice(status: InvoiceStatus.PAID)), "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");

    [Fact]
    public Task OtherCompanyCannotCancel() =>
        Assert.ThrowsAsync<BillingException>(() => Cancel(_w.MemberInvoice(), company: Guid.NewGuid()));
}
