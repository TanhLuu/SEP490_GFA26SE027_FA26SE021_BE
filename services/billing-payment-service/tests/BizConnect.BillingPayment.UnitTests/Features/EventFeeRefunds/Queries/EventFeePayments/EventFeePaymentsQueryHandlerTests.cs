using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Queries.EventFeePayments;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.EventFeeRefunds.Queries.EventFeePayments;

public sealed class EventFeePaymentsQueryHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Ledger _ledger = new();
    private readonly RefundLedger _refunds;

    public EventFeePaymentsQueryHandlerTests() => _refunds = new(_ledger);

    private Task<IReadOnlyList<EventFeePaymentView>> Read(IReadOnlyList<Guid> registrations, BillingServiceActor? caller = null) =>
        new EventFeePaymentsQueryHandler(_refunds, caller ?? Services.Caller("community-event-service", _tenant, "billing.event-fee.read"))
            .Handle(new(new EventFeePaymentsRequest(_tenant, registrations)), default);

    [Fact]
    public async Task ReturnsCollectedAmountAndRefundOfEachRegistration()
    {
        var refunded = Guid.NewGuid();
        var waiting = Guid.NewGuid();
        var invoice = _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), refunded, InvoiceStatus.PAID));
        _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), waiting, InvoiceStatus.PAID));
        _refunds.Add(invoice, refunded, Guid.NewGuid());

        var rows = await Read([refunded, waiting, Guid.NewGuid()]);

        Assert.Equal(2, rows.Count);
        Assert.NotNull(rows.Single(r => r.RegistrationId == refunded).Refund);
        Assert.Null(rows.Single(r => r.RegistrationId == waiting).Refund);
        Assert.All(rows, r => Assert.Equal(300000m, r.PaidAmount));
    }

    [Fact]
    public async Task LeavesOutFeesThatWereNotCollected()
    {
        var paid = Guid.NewGuid();
        var voided = Guid.NewGuid();
        var issued = Guid.NewGuid();
        _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), paid, InvoiceStatus.PAID));
        _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), voided, InvoiceStatus.VOID));
        _ledger.Add(Make.EventFee(_tenant, Guid.NewGuid(), issued, InvoiceStatus.ISSUED));

        var rows = await Read([paid, voided, issued]);

        Assert.Equal(paid, Assert.Single(rows).RegistrationId);
    }

    [Fact]
    public Task EmptyRequestIsRejected() => Expect.Failure(() => Read([]), "INVALID_EVENT_FEE_PAYMENTS");

    [Fact]
    public Task CallerWithoutReadPermissionIsRejected() =>
        Expect.Failure(() => Read([Guid.NewGuid()], Services.Caller("community-event-service", _tenant, "billing.event-fee.create")), "EVENT_FEE_CALLER_FORBIDDEN");
}
