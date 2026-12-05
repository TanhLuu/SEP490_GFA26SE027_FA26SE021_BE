using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Queries.EventFeeRefundHistory;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.EventFeeRefunds.Queries.EventFeeRefundHistory;

public sealed class EventFeeRefundHistoryQueryHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _registration = Guid.NewGuid();
    private readonly Ledger _ledger = new();
    private readonly RefundLedger _refunds;

    public EventFeeRefundHistoryQueryHandlerTests() => _refunds = new(_ledger);

    private Task<IReadOnlyList<EventFeeRefundHistoryView>> Read(BillingServiceActor? caller = null) =>
        new EventFeeRefundHistoryQueryHandler(_refunds, caller ?? Services.Caller("community-event-service", _tenant, "billing.event-fee.read"))
            .Handle(new(new EventFeeRefundHistoryRequest(_tenant, _registration)), default);

    private static void Withdraw(EventFeeRefund refund, string reason) =>
        (refund.Status, refund.RevokedBy, refund.RevokedAt, refund.RevokeReason) = (ExternalRefundStatus.REVOKED, Guid.NewGuid(), refund.ConfirmedAt.AddMinutes(5), reason);

    [Fact]
    public async Task ListsEveryStatementNewestFirstWithWithdrawalReasons()
    {
        var invoice = _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID));
        var first = _refunds.Add(invoice, _registration, Guid.NewGuid());
        first.ConfirmedAt = TestData.T0.AddHours(-3);
        Withdraw(first, "Nhập sai ngày");
        var second = _refunds.Add(invoice, _registration, Guid.NewGuid());
        second.ConfirmedAt = TestData.T0.AddHours(-2);
        Withdraw(second, "Chưa chuyển khoản");
        var current = _refunds.Add(invoice, _registration, Guid.NewGuid());

        var history = await Read();

        Assert.Equal([current.EventFeeRefundId, second.EventFeeRefundId, first.EventFeeRefundId], history.Select(h => h.EventFeeRefundId));
        Assert.Equal((ExternalRefundStatus.CONFIRMED, (string?)null), (history[0].Status, history[0].RevokeReason));
        Assert.Equal(["Chưa chuyển khoản", "Nhập sai ngày"], history.Skip(1).Select(h => h.RevokeReason));
    }

    [Fact]
    public async Task InvoiceWithoutStatementsHasEmptyHistory()
    {
        _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), _registration, InvoiceStatus.PAID));

        Assert.Empty(await Read());
    }

    [Fact]
    public Task UnknownRegistrationIsNotFound() => Expect.Failure(() => Read(), "INVOICE_NOT_FOUND");

    [Fact]
    public Task CallerWithoutReadPermissionIsRejected() =>
        Expect.Failure(() => Read(Services.Caller("community-event-service", _tenant, "billing.event-fee.create")), "EVENT_FEE_CALLER_FORBIDDEN");
}
