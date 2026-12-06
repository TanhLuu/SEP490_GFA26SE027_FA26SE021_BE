using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Commands.RecordEventFeeRefund;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.EventFeeRefunds.Commands.RecordEventFeeRefund;

public sealed class RecordEventFeeRefundCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _registration = Guid.NewGuid();
    private readonly Guid _admin = Guid.NewGuid();
    private readonly Ledger _ledger = new();
    private readonly RefundLedger _refunds;

    public RecordEventFeeRefundCommandHandlerTests() => _refunds = new(_ledger);

    private Task<EventFeePaymentView> Record(DateOnly? on = null, string? note = "VCB 123456", Guid? registration = null, BillingServiceActor? caller = null) =>
        new RecordEventFeeRefundCommandHandler(_refunds, caller ?? Services.Events(_tenant), new FixedClock())
            .Handle(new(new EventFeeRefundRequest(_tenant, registration ?? _registration, _admin, on ?? new DateOnly(2026, 10, 31), note)), default);

    private void Paid() => _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID));

    [Fact]
    public async Task RecordsTheCollectedAmountAsRefunded()
    {
        Paid();

        var view = await Record();

        var refund = Assert.Single(_refunds.Refunds);
        Assert.Equal(refund.EventFeeRefundId, view.Refund!.EventFeeRefundId);
        Assert.Equal((ExternalRefundStatus.CONFIRMED, 300000m, _admin, "VCB 123456"), (refund.Status, refund.Amount, refund.ConfirmedBy, refund.Note));
        Assert.Equal((300000m, new DateOnly(2026, 10, 31)), (view.Refund!.Amount, view.Refund.RefundedOn));
        Assert.Equal(InvoiceStatus.PAID, view.Status);
    }

    [Fact]
    public async Task BankReferenceIsRequired()
    {
        Paid();

        await Expect.Failure(() => Record(note: "   "), "EVENT_FEE_REFUND_REFERENCE_REQUIRED");
        Assert.Empty(_refunds.Refunds);
    }

    [Fact]
    public async Task SecondStatementForTheSameInvoiceIsRejected()
    {
        Paid();
        await Record();

        await Expect.Failure(() => Record(), "EVENT_FEE_REFUND_ALREADY_RECORDED");
        Assert.Single(_refunds.Refunds);
    }

    [Fact]
    public Task UncollectedFeeIsRejected()
    {
        _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration));
        return Expect.Failure(() => Record(), "EVENT_FEE_NOT_COLLECTED");
    }

    [Fact]
    public Task RegistrationWithoutInvoiceIsNotFound() => Expect.Failure(() => Record(), "INVOICE_NOT_FOUND");

    [Fact]
    public Task RefundDateInTheFutureIsRejected()
    {
        Paid();
        return Expect.Failure(() => Record(on: new DateOnly(2026, 11, 1)), "INVALID_EVENT_FEE_REFUND_DATE");
    }

    [Fact]
    public Task RefundDateBeforeThePaymentIsRejected()
    {
        var invoice = Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID);
        invoice.PaidAt = TestData.T0.AddDays(-2);
        _ledger.Add(invoice);
        return Expect.Failure(() => Record(on: new DateOnly(2026, 10, 28)), "INVALID_EVENT_FEE_REFUND_DATE");
    }

    [Fact]
    public Task NoteLongerThan500CharactersIsRejected()
    {
        Paid();
        return Expect.Failure(() => Record(note: new string('x', 501)), "INVALID_EVENT_FEE_REFUND_NOTE");
    }

    [Fact]
    public Task OtherServiceCannotRecord()
    {
        Paid();
        return Expect.Failure(() => Record(caller: Services.Membership(_tenant)), "EVENT_FEE_CALLER_FORBIDDEN");
    }
}
