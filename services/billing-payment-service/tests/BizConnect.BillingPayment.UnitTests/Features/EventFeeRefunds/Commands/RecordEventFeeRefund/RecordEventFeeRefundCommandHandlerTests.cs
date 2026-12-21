using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Commands.RecordEventFeeRefund;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.EventFeeRefunds.Commands.RecordEventFeeRefund;

/// <summary>
/// The association transfers a refund outside BizConnect and records it here: one statement per collected fee, for the
/// full collected amount, with a bank reference and a Vietnam calendar date between the payment day and today.
/// The invoice itself stays PAID.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RecordEventFeeRefundCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _registration = Guid.NewGuid();
    private readonly Guid _admin = Guid.NewGuid();
    private readonly Ledger _ledger = new();
    private readonly RefundLedger _refunds;

    public RecordEventFeeRefundCommandHandlerTests() => _refunds = new(_ledger);

    // TestData.T0 is 2026-10-31 10:00 in Vietnam.
    private static readonly DateOnly Today = new(2026, 10, 31);

    private Task<EventFeePaymentView> Record(DateOnly? on = null, string? note = "VCB 123456", BillingServiceActor? caller = null) =>
        new RecordEventFeeRefundCommandHandler(_refunds, caller ?? Services.Events(_tenant), new FixedClock())
            .Handle(new(new EventFeeRefundRequest(_tenant, _registration, _admin, on ?? Today, note)), default);

    private Invoice Fee(InvoiceStatus status = InvoiceStatus.PAID) => _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, status));

    private async Task Refused(string code, DateOnly? on = null, string? note = "VCB 123456", BillingServiceActor? caller = null)
    {
        await Expect.Failure(() => Record(on, note, caller), code);
        Assert.Empty(_refunds.Refunds);
        Assert.Equal(0, _refunds.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RecordsTheCollectedAmountAsRefunded()
    {
        var invoice = Fee();

        var view = await Record();

        var refund = Assert.Single(_refunds.Refunds);
        Assert.Equal((ExternalRefundStatus.CONFIRMED, 300000m, _admin, "VCB 123456", Today), (refund.Status, refund.Amount, refund.ConfirmedBy, refund.Note, refund.RefundedOn));
        Assert.Equal(refund.EventFeeRefundId, view.Refund!.EventFeeRefundId);
        Assert.Equal((InvoiceStatus.PAID, 300000m), (invoice.Status, invoice.PaidAmount));
        Assert.Equal(1, _refunds.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task UncollectedFeeCannotBeRefunded()
    {
        Fee(InvoiceStatus.ISSUED);
        return Refused("EVENT_FEE_NOT_COLLECTED");
    }

    [Trait("Type", "A")]
    [Fact]
    public Task BankReferenceIsRequired()
    {
        Fee();
        return Refused("EVENT_FEE_REFUND_REFERENCE_REQUIRED", note: "   ");
    }

    [Trait("Type", "A")]
    [Fact]
    public Task RefundCannotPrecedeThePaymentDayInVietnam()
    {
        var invoice = Fee();
        // 18:00 UTC on 30 October is already 31 October in Vietnam.
        invoice.PaidAt = new DateTimeOffset(2026, 10, 30, 18, 0, 0, TimeSpan.Zero);
        return Refused("INVALID_EVENT_FEE_REFUND_DATE", new DateOnly(2026, 10, 30));
    }
}
