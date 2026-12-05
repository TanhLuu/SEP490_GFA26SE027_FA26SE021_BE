using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Commands.RevokeEventFeeRefund;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.EventFeeRefunds.Commands.RevokeEventFeeRefund;

public sealed class RevokeEventFeeRefundCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _registration = Guid.NewGuid();
    private readonly Guid _admin = Guid.NewGuid();
    private readonly Ledger _ledger = new();
    private readonly RefundLedger _refunds;

    public RevokeEventFeeRefundCommandHandlerTests() => _refunds = new(_ledger);

    private Task<EventFeePaymentView> Revoke(Guid refundId, string reason = "Bấm nhầm") =>
        new RevokeEventFeeRefundCommandHandler(_refunds, Services.Events(_tenant), new FixedClock())
            .Handle(new(new EventFeeRefundRevokeRequest(_tenant, _registration, _admin, refundId, reason)), default);

    [Fact]
    public async Task RevokedStatementIsKeptAsHistory()
    {
        var invoice = _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID));
        var refund = _refunds.Add(invoice, _registration, Guid.NewGuid());

        var view = await Revoke(refund.EventFeeRefundId);

        Assert.Null(view.Refund);
        Assert.Equal((ExternalRefundStatus.REVOKED, _admin, "Bấm nhầm", TestData.T0), (refund.Status, refund.RevokedBy, refund.RevokeReason, refund.RevokedAt));
        Assert.Single(_refunds.Refunds);
    }

    [Fact]
    public Task ReasonIsRequired()
    {
        var invoice = _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID));
        var refund = _refunds.Add(invoice, _registration, Guid.NewGuid());
        return Expect.Failure(() => Revoke(refund.EventFeeRefundId, "  "), "EVENT_FEE_REFUND_REASON_REQUIRED");
    }

    [Fact]
    public async Task MissingCurrentStatementRequiresReload()
    {
        _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID));
        var error = await Assert.ThrowsAsync<BillingException>(() => Revoke(Guid.NewGuid()));

        Assert.Equal((409, "EVENT_FEE_REFUND_CHANGED"), (error.Status, error.Code));
        Assert.Equal(0, _refunds.Saves);
    }

    [Fact]
    public async Task RefundIdIsRequired()
    {
        var error = await Assert.ThrowsAsync<BillingException>(() => Revoke(Guid.Empty));

        Assert.Equal((400, "INVALID_EVENT_FEE_REFUND_ID"), (error.Status, error.Code));
        Assert.Equal(0, _refunds.Saves);
    }

    [Fact]
    public async Task DifferentStatementIdDoesNotWithdrawCurrentStatement()
    {
        var invoice = _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID));
        var refund = _refunds.Add(invoice, _registration, _admin);

        var error = await Assert.ThrowsAsync<BillingException>(() => Revoke(Guid.NewGuid()));

        Assert.Equal((409, "EVENT_FEE_REFUND_CHANGED"), (error.Status, error.Code));
        Assert.Equal(ExternalRefundStatus.CONFIRMED, refund.Status);
        Assert.Null(refund.RevokedAt);
        Assert.Equal(0, _refunds.Saves);
    }

    [Fact]
    public async Task SecondSequentialWithdrawalRequiresReload()
    {
        var invoice = _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID));
        var refund = _refunds.Add(invoice, _registration, _admin);
        await Revoke(refund.EventFeeRefundId);
        var savesBefore = _refunds.Saves;

        var error = await Assert.ThrowsAsync<BillingException>(() => Revoke(refund.EventFeeRefundId, "Lý do khác"));

        Assert.Equal((409, "EVENT_FEE_REFUND_CHANGED"), (error.Status, error.Code));
        Assert.Equal("Bấm nhầm", refund.RevokeReason);
        Assert.Equal(savesBefore, _refunds.Saves);
        Assert.Single(_refunds.Refunds);
    }

    [Fact]
    public async Task StaleWithdrawalDoesNotWithdrawReplacementStatement()
    {
        var invoice = _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID));
        var first = _refunds.Add(invoice, _registration, _admin);
        await Revoke(first.EventFeeRefundId);
        var second = _refunds.Add(invoice, _registration, _admin);
        var savesBefore = _refunds.Saves;

        var error = await Assert.ThrowsAsync<BillingException>(() => Revoke(first.EventFeeRefundId, "Tab cũ"));

        Assert.Equal((409, "EVENT_FEE_REFUND_CHANGED"), (error.Status, error.Code));
        Assert.Equal(ExternalRefundStatus.CONFIRMED, second.Status);
        Assert.Null(second.RevokedAt);
        Assert.Null(second.RevokedBy);
        Assert.Null(second.RevokeReason);
        Assert.Equal("Bấm nhầm", first.RevokeReason);
        Assert.Equal(savesBefore, _refunds.Saves);
        Assert.Equal(2, _refunds.Refunds.Count);
        Assert.Equal(InvoiceStatus.PAID, invoice.Status);
    }
}
