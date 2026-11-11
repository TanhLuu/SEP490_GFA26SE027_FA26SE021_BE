using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;

namespace BizConnect.CommunityEvent.UnitTests.Domain;

// FN-048-01 View and register for events
public sealed class EventRegistrationRulesTests
{

    [Fact, UnitCase("FN-048-01", "UTCID29", "B", Pre = "Paid event full; registration PENDING_PAYMENT with its invoice recorded", Input = "Verified payment for that invoice when capacity is already used",
        Return = "Registration stays PENDING_PAYMENT", Exception = "EventStateException (capacity exceeded)")]
    public void FN048_01_UTCID29_RejectsConfirmationBeyondCapacity()
    {
        var e = TestData.Event(EventStatus.OPEN, true);
        var r = TestData.Registration(e);
        var invoice = Guid.NewGuid();
        EventRegistrationRules.RecordInvoice(r, invoice);

        Assert.Throws<EventStateException>(() => EventRegistrationRules.ConfirmVerifiedPayment(r, e, invoice, 3));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
    }

    [Fact, UnitCase("FN-048-01", "UTCID23", "A", Pre = "Pending paid registration already linked to invoice I1", Input = "RecordInvoice with a different invoice I2",
        Return = "Invoice link stays I1", Exception = "EventStateException")]
    public void FN048_01_UTCID23_SecondInvoiceCannotReplaceLinkedInvoice()
    {
        var e = TestData.Event(EventStatus.OPEN, true);
        var r = TestData.Registration(e);
        var first = Guid.NewGuid();
        EventRegistrationRules.RecordInvoice(r, first);

        Assert.Throws<EventStateException>(() => EventRegistrationRules.RecordInvoice(r, Guid.NewGuid()));
        Assert.Equal(first, r.BillingInvoiceId);
    }

    [Fact, UnitCase("FN-048-01", "UTCID30", "B", Pre = "Pending paid registration; capacity 2 with 2 seats occupied (its hold included)", Input = "ConfirmVerifiedPayment for the linked invoice",
        Return = "Registration CONFIRMED", Exception = "None")]
    public void FN048_01_UTCID30_ConfirmationAtExactCapacityIsAllowed()
    {
        var e = TestData.Event(EventStatus.OPEN, true);
        var r = TestData.Registration(e);
        var invoice = Guid.NewGuid();
        EventRegistrationRules.RecordInvoice(r, invoice);

        EventRegistrationRules.ConfirmVerifiedPayment(r, e, invoice, 2);

        Assert.Equal(EventRegistrationStatus.CONFIRMED, r.Status);
    }

    [Fact, UnitCase("FN-048-01", "UTCID24", "A", Pre = "Pending paid registration linked to invoice I1", Input = "ConfirmVerifiedPayment for unrelated invoice I2",
        Return = "Registration stays PENDING_PAYMENT", Exception = "EventStateException")]
    public void FN048_01_UTCID24_PaymentForUnrelatedInvoiceIsRejected()
    {
        var e = TestData.Event(EventStatus.OPEN, true);
        var r = TestData.Registration(e);
        EventRegistrationRules.RecordInvoice(r, Guid.NewGuid());

        Assert.Throws<EventStateException>(() => EventRegistrationRules.ConfirmVerifiedPayment(r, e, Guid.NewGuid(), 1));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
    }
}
