using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Events;
public sealed class EventRegistration
{
    private EventRegistration()
    {
    }

    public Guid RegistrationId { get; private set; }
    public Guid EventId { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid? MembershipId { get; private set; }
    public EventRegistrationStatus Status { get; private set; }
    public DateTimeOffset RegisteredAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public Guid? BillingInvoiceId { get; private set; }
    public DateTimeOffset? HoldExpiresAt { get; private set; }
    public long Version { get; private set; }

    public static EventRegistration Create(Event e, Guid account, Guid company, Guid? membership, long occupied, DateTimeOffset now)
    {
        e.EnsureRegistrationOpen(now);
        if (account == Guid.Empty || company == Guid.Empty || membership == Guid.Empty || (e.Visibility == ContentVisibility.MEMBERS_ONLY && membership is null))
            throw new ArgumentException("Valid participant context required.");
        if (occupied < 0)
            throw new ArgumentException("Invalid capacity count.");
        var registration = new EventRegistration()
        {
            RegistrationId = Guid.NewGuid(),
            EventId = e.EventId,
            AccountId = account,
            CompanyId = company,
            MembershipId = e.Visibility == ContentVisibility.MEMBERS_ONLY ? membership : null,
            RegisteredAt = now.ToUniversalTime(),
            Status = e.Capacity is not null && occupied >= e.Capacity ? EventRegistrationStatus.WAITLISTED : e.PaymentRequired ? EventRegistrationStatus.PENDING_PAYMENT : EventRegistrationStatus.CONFIRMED
        };
        if (registration.Status == EventRegistrationStatus.PENDING_PAYMENT)
            registration.HoldExpiresAt = HoldDeadline(e, now);
        return registration;
    }

    public static DateTimeOffset HoldDeadline(Event e, DateTimeOffset now) => new[]
    {
        now.AddMinutes(15),
        e.RegistrationClosesAt ?? e.StartsAt,
        e.StartsAt
    }.Min().ToUniversalTime();
    public void Promote(Event e, long occupied, DateTimeOffset now)
    {
        e.EnsureRegistrationOpen(now);
        if (Status != EventRegistrationStatus.WAITLISTED || e.Capacity is { } capacity && occupied >= capacity)
            throw new EventStateException();
        Status = e.PaymentRequired ? EventRegistrationStatus.PENDING_PAYMENT : EventRegistrationStatus.CONFIRMED;
        HoldExpiresAt = e.PaymentRequired ? HoldDeadline(e, now) : null;
    }

    public void CheckVersion(long version)
    {
        if (version <= 0 || version != Version)
            throw new EventStateException("Stale registration version.");
    }

    public void Cancel(Event e, DateTimeOffset now)
    {
        e.EnsureCanCancelRegistration(now);
        if (Status is not (EventRegistrationStatus.CONFIRMED or EventRegistrationStatus.PENDING_PAYMENT or EventRegistrationStatus.WAITLISTED))
            throw new EventStateException();
        Status = EventRegistrationStatus.CANCELLED;
        CancelledAt = now.ToUniversalTime();
    }

    public void RecordInvoice(Guid invoice)
    {
        if (invoice == Guid.Empty)
            throw new ArgumentException("Invoice identifier required.");
        if (BillingInvoiceId is not null && BillingInvoiceId != invoice)
            throw new EventStateException("Invoice reference mismatch.");
        if (Status == EventRegistrationStatus.CONFIRMED && BillingInvoiceId == invoice)
            return;
        // A late invoice may be correlated to cancelled history, but never revives it.
        if (Status is not (EventRegistrationStatus.PENDING_PAYMENT or EventRegistrationStatus.CANCELLED))
            throw new EventStateException();
        BillingInvoiceId = invoice;
    }

    public void CancelFailedPayment(DateTimeOffset now)
    {
        if (Status == EventRegistrationStatus.CANCELLED)
            return;
        if (Status != EventRegistrationStatus.PENDING_PAYMENT)
            throw new EventStateException();
        Status = EventRegistrationStatus.CANCELLED;
        CancelledAt = now.ToUniversalTime();
    }

    public void ConfirmVerifiedPayment(Event e, Guid invoice, long occupied)
    {
        if (!e.PaymentRequired || invoice == Guid.Empty || BillingInvoiceId != invoice)
            throw new EventStateException("Invoice reference mismatch.");
        if (Status == EventRegistrationStatus.CONFIRMED)
            return;
        if (Status != EventRegistrationStatus.PENDING_PAYMENT || e.Status is EventStatus.CANCELLED or EventStatus.COMPLETED)
            throw new EventStateException();
        // PENDING_PAYMENT already reserves a seat. Confirmation cannot acquire another.
        if (e.Capacity is not null && occupied > e.Capacity)
            throw new EventStateException("Capacity invariant violated.");
        Status = EventRegistrationStatus.CONFIRMED;
    }
}
