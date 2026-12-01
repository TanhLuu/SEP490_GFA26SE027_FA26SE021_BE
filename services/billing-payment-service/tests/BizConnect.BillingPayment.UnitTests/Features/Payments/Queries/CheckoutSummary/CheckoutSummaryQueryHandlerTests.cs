using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Queries.CheckoutSummary;
using BizConnect.BillingPayment.Application.Features.Payments.Queries.Get;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Queries.CheckoutSummary;

public sealed class CheckoutSummaryQueryHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<InvoiceCheckoutSummary> Summary(BillingIdentity who, Guid invoice) =>
        new CheckoutSummaryQueryHandler(_w.Settlement(), Who.Actor(who)).Handle(new CheckoutSummaryQuery(invoice), default);

    [Fact]
    public Task SuperAdminCannotReadPaymentDetailsOfABusinessInvoice() =>
        Expect.Failure(() => Summary(Who.SuperAdmin(), _w.MemberInvoice().InvoiceId), "PAYMENT_SCOPE_FORBIDDEN");

    [Fact]
    public async Task InvoiceStaffReadPaymentDetailsOfTheirAssociation()
    {
        var invoice = _w.MemberInvoice().InvoiceId;

        Assert.Equal(500000m, (await Summary(Who.InvoiceStaff(_w.Tenant), invoice)).RemainingAmount);
        await Expect.Failure(() => Summary(Who.Custom(_w.Tenant), invoice), "PAYMENT_SCOPE_FORBIDDEN");
        await Expect.Failure(() => Summary(Who.InvoiceStaff(Guid.NewGuid()), invoice), "PAYMENT_SCOPE_FORBIDDEN");
    }

    [Fact]
    public async Task CheckoutSummaryShowsRemaining() =>
        Assert.Equal(500000m, (await Summary(Who.Owner(_w.Company), _w.MemberInvoice().InvoiceId)).RemainingAmount);
}
