using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Commands.RevokeEventFeeRefund;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.EventFeeRefunds.Commands.RevokeEventFeeRefund;

/// <summary>
/// A wrongly recorded refund statement is withdrawn with a reason and kept as history. Only the statement the admin last
/// saw may be withdrawn; the collected invoice is untouched.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RevokeEventFeeRefundCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _registration = Guid.NewGuid();
    private readonly Guid _admin = Guid.NewGuid();
    private readonly Ledger _ledger = new();
    private readonly RefundLedger _refunds;
    private readonly Invoice _invoice;

    public RevokeEventFeeRefundCommandHandlerTests()
    {
        _refunds = new(_ledger);
        _invoice = _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID));
    }

    private Task<EventFeePaymentView> Revoke(Guid refundId, string reason = "Bấm nhầm", BillingServiceActor? caller = null) =>
        new RevokeEventFeeRefundCommandHandler(_refunds, caller ?? Services.Events(_tenant), new FixedClock())
            .Handle(new(new EventFeeRefundRevokeRequest(_tenant, _registration, _admin, refundId, reason)), default);

    private async Task Refused(Guid refundId, string code, string reason = "Bấm nhầm", BillingServiceActor? caller = null)
    {
        await Expect.Failure(() => Revoke(refundId, reason, caller), code);
        Assert.All(_refunds.Refunds, r => Assert.Equal(ExternalRefundStatus.CONFIRMED, r.Status));
        Assert.Equal(0, _refunds.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RevokedStatementIsKeptAsHistory()
    {
        var refund = _refunds.Add(_invoice, _registration, Guid.NewGuid());

        var view = await Revoke(refund.EventFeeRefundId);

        Assert.Null(view.Refund);
        Assert.Equal((ExternalRefundStatus.REVOKED, _admin, "Bấm nhầm", TestData.T0), (refund.Status, refund.RevokedBy, refund.RevokeReason, refund.RevokedAt));
        Assert.Single(_refunds.Refunds);
        Assert.Equal((InvoiceStatus.PAID, 300000m), (_invoice.Status, _invoice.PaidAmount));
        Assert.Equal(1, _refunds.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task ReasonIsRequired() =>
        Refused(_refunds.Add(_invoice, _registration, Guid.NewGuid()).EventFeeRefundId, "EVENT_FEE_REFUND_REASON_REQUIRED", "  ");

    [Trait("Type", "B")]
    [Fact]
    public async Task FiveHundredCharacterReasonIsKeptInFull()
    {
        var refund = _refunds.Add(_invoice, _registration, Guid.NewGuid());
        var reason = new string('a', 500);

        await Revoke(refund.EventFeeRefundId, reason);

        Assert.Equal(ExternalRefundStatus.REVOKED, refund.Status);
        Assert.Equal(reason, refund.RevokeReason);
        Assert.Equal(1, _refunds.Saves);
    }
}
