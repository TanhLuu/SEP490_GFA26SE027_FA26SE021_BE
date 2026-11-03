using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;

namespace BizConnect.CommunityEvent.UnitTests.Domain;

// FN-048-04 Apply trusted event fee billing outcomes
public sealed class EventRegistrationRulesTests
{

    [Fact, UnitCase("FN-048-04", "UTCID01", "B", Pre = "Valid stored state", Input = "EventRegistrationRules: rejects Confirmation Beyond Capacity",
        Return = "No result; mutation is rejected", Exception = "EventStateException")]
    public void FN048_04_UTCID01_RejectsConfirmationBeyondCapacity()
    {
        var e = TestData.Event(EventStatus.OPEN, true);
        var r = TestData.Registration(e);
        var invoice = Guid.NewGuid();
        EventRegistrationRules.RecordInvoice(r, invoice);

        Assert.Throws<EventStateException>(() => EventRegistrationRules.ConfirmVerifiedPayment(r, e, invoice, 3));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
    }
}
