using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelEventFees;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments.Commands.PaymentCancelEventFees;

/// <summary>
/// Cancelling registrations voids their unpaid event fees after PayOS confirms each checkout closed. A collected fee blocks
/// a registration cancellation; a whole-event cancellation keeps collected fees as they are, since BizConnect does not refund.
/// </summary>
[Trait("Scope", "Core")]
public sealed class PaymentCancelEventFeesCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Invoice EventInvoice(InvoiceStatus status = InvoiceStatus.ISSUED)
    {
        var invoice = _w.Ledger.Add(Make.EventFee(_w.Tenant, _w.Company, Guid.NewGuid(), status));
        if (status == InvoiceStatus.PAID)
            invoice.PaidAmount = invoice.TotalAmount;
        return invoice;
    }

    private Task Cancel(IReadOnlyList<Guid> registrations, bool keepCollected = false, Guid? operation = null, BillingServiceActor? caller = null) =>
        new PaymentCancelEventFeesCommandHandler(_w.Cancellation(null), _w.Settlement(), _w.Ledger, _w.Ledger, _w.Ledger, _w.Clock)
            .Handle(new(_w.Tenant, operation ?? Guid.NewGuid(), registrations, caller ?? Services.Events(_w.Tenant), keepCollected), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task UnpaidRegistrationsAreVoided()
    {
        var (first, second) = (EventInvoice(), EventInvoice());

        await Cancel([first.SourceId, second.SourceId]);

        Assert.Equal((InvoiceStatus.VOID, InvoiceStatus.VOID), (first.Status, second.Status));
        Assert.All(_w.Ledger.History, h => Assert.Equal("Unpaid event registration cancelled", h.Reason));
        Assert.Equal(2, _w.Ledger.History.Count);
        Assert.Equal(1, _w.Ledger.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CollectedFeeBlocksRegistrationCancellation()
    {
        var (paid, unpaid) = (EventInvoice(InvoiceStatus.PAID), EventInvoice());

        await Expect.Failure(() => Cancel([paid.SourceId, unpaid.SourceId]), "EVENT_PAYMENT_ALREADY_COLLECTED");

        // All or nothing: the unpaid registration is not voided either.
        Assert.Equal((InvoiceStatus.PAID, InvoiceStatus.ISSUED), (paid.Status, unpaid.Status));
        Assert.Empty(_w.Ledger.History);
        Assert.Equal(0, _w.Ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task EventCancellationKeepsCollectedFeesAndVoidsTheRest()
    {
        var (paid, unpaid) = (EventInvoice(InvoiceStatus.PAID), EventInvoice());

        await Cancel([paid.SourceId, unpaid.SourceId], keepCollected: true);

        Assert.Equal((InvoiceStatus.PAID, paid.TotalAmount, InvoiceStatus.VOID), (paid.Status, paid.PaidAmount, unpaid.Status));
        Assert.Equal(unpaid.InvoiceId, Assert.Single(_w.Ledger.History).InvoiceId);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CallerBoundToAnotherAssociationIsRejected()
    {
        var invoice = EventInvoice();

        await Expect.Failure(() => Cancel([invoice.SourceId], caller: Services.Events(Guid.NewGuid())), "EVENT_FEE_CALLER_FORBIDDEN");

        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status);
    }
}
