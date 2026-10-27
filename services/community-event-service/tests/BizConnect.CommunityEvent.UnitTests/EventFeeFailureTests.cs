using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Domain.Events;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class EventFeeFailureTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 13, 8, 0, 0, TimeSpan.Zero);
    private static Event Open(bool paid)
    {
        var e = Event.Create(Guid.NewGuid(), Guid.NewGuid(), new("Event", Now.AddHours(1), Now.AddHours(2), PaymentRequired: paid, VenueName: "Test venue"), Now);
        e.Transition("publish", Now); e.Transition("open", Now); return e;
    }
    [Fact]
    public void TrustedInvoiceFailureReleasesPendingSeatEvenAfterCancellationWindow()
    {
        var registration = EventRegistration.Create(Open(true), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, Now);
        registration.CancelFailedPayment(Now.AddHours(3));
        registration.CancelFailedPayment(Now.AddHours(4));
        Assert.Equal(EventRegistrationStatus.CANCELLED, registration.Status);
        Assert.Equal(Now.AddHours(3), registration.CancelledAt);
    }
    [Fact]
    public void FailureCannotCancelConfirmedRegistration()
    {
        var registration = EventRegistration.Create(Open(false), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, Now);
        Assert.Throws<EventStateException>(() => registration.CancelFailedPayment(Now));
        Assert.Equal(EventRegistrationStatus.CONFIRMED, registration.Status);
    }
}
