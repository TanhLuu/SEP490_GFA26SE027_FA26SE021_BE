using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Cancel;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.MembershipFeeInvoices.Commands.Cancel;

/// <summary>
/// Company Membership withdraws a fee obligation: the matching unpaid invoice of that company is voided once,
/// and a collected fee is never voided.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CancelCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private BillingServiceActor Membership => Services.Caller("company-membership-service", _w.Tenant, "billing.membership-fee.cancel");

    private Task<PaymentCancellationView> Cancel(Invoice invoice, Guid? company = null, string reason = "Doanh nghiệp rút đơn", BillingServiceActor? caller = null) =>
        new CancelCommandHandler(_w.Cancellation(null), caller ?? Membership)
            .Handle(new(_w.Tenant, invoice.SourceId, company ?? _w.Company, invoice.InvoiceId, new(Guid.NewGuid(), reason)), default);

    private async Task Refused(Invoice invoice, string code, Guid? company = null, string reason = "Doanh nghiệp rút đơn", BillingServiceActor? caller = null)
    {
        var status = invoice.Status;

        await Expect.Failure(() => Cancel(invoice, company, reason, caller), code);

        Assert.Equal(status, invoice.Status);
        Assert.Empty(_w.Ledger.History);
        Assert.Equal(0, _w.Ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task UnpaidInvoiceIsVoidedWithTheReason()
    {
        var invoice = _w.MemberInvoice();

        var result = await Cancel(invoice);

        Assert.Equal(InvoiceStatus.VOID, result.Status);
        var history = Assert.Single(_w.Ledger.History);
        Assert.Equal(("Doanh nghiệp rút đơn", ActorType.SYSTEM), (history.Reason, history.ChangedByType));
        Assert.Equal(InvoiceEvents.StatusChanged, Assert.Single(_w.Ledger.Events).EventType);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RepeatedCancellationAddsNoSecondHistory()
    {
        var invoice = _w.MemberInvoice();
        await Cancel(invoice);

        var again = await Cancel(invoice);

        Assert.Equal(InvoiceStatus.VOID, again.Status);
        Assert.Single(_w.Ledger.History);
        Assert.Single(_w.Ledger.Events);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task CollectedFeeIsNotVoided() =>
        Refused(_w.MemberInvoice(status: InvoiceStatus.PAID), "SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED");

    [Trait("Type", "A")]
    [Fact]
    public Task CallerNeedsTheCancelPermission() =>
        Refused(_w.MemberInvoice(), "MEMBERSHIP_INVOICE_CALLER_FORBIDDEN", caller: Services.Membership(_w.Tenant));
}
