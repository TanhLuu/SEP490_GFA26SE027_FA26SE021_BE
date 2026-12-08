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


}
