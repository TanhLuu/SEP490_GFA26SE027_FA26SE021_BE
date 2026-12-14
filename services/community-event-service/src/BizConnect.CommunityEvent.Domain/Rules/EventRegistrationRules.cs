using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class EventRegistrationRules
{
    public static EventRegistration Create(Event e, Guid account, Guid company, Guid? membership, long occupied, DateTimeOffset now)
    {
        EventRules.EnsureRegistrationOpen(e, now);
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
            registration.HoldExpiresAt = EventRegistrationRules.HoldDeadline(e, now);
        return registration;
    }

    public static DateTimeOffset HoldDeadline(Event e, DateTimeOffset now) => new[]
    {
        now.AddMinutes(15),
        e.RegistrationClosesAt ?? e.StartsAt,
        e.StartsAt
    }.Min().ToUniversalTime();
    public static void Promote(EventRegistration entity, Event e, long occupied, DateTimeOffset now)
    {
        EventRules.EnsureRegistrationOpen(e, now);
        if (entity.Status != EventRegistrationStatus.WAITLISTED || e.Capacity is { } capacity && occupied >= capacity)
            throw new EventStateException();
        entity.Status = e.PaymentRequired ? EventRegistrationStatus.PENDING_PAYMENT : EventRegistrationStatus.CONFIRMED;
        entity.HoldExpiresAt = e.PaymentRequired ? EventRegistrationRules.HoldDeadline(e, now) : null;
    }

    public static void CheckVersion(EventRegistration entity, long version)
    {
        if (version <= 0 || version != entity.Version)
            throw new EventStateException("Stale registration version.");
    }

    public static void Cancel(EventRegistration entity, Event e, DateTimeOffset now)
    {
        EventRules.EnsureCanCancelRegistration(e, now);
        if (entity.Status is not (EventRegistrationStatus.CONFIRMED or EventRegistrationStatus.PENDING_PAYMENT or EventRegistrationStatus.WAITLISTED))
            throw new EventStateException();
        entity.Status = EventRegistrationStatus.CANCELLED;
        entity.CancelledAt = now.ToUniversalTime();
    }

    /// <summary>Registration has closed: a waitlisted company can no longer get a seat, so its request ends.</summary>
    public static void CloseWaitlist(EventRegistration entity, DateTimeOffset now)
    {
        if (entity.Status != EventRegistrationStatus.WAITLISTED)
            throw new EventStateException();
        entity.Status = EventRegistrationStatus.CANCELLED;
        entity.CancelledAt = now.ToUniversalTime();
    }

    public static void RecordInvoice(EventRegistration entity, Guid invoice)
    {
        if (invoice == Guid.Empty)
            throw new ArgumentException("Invoice identifier required.");
        if (entity.BillingInvoiceId is not null && entity.BillingInvoiceId != invoice)
            throw new EventStateException("Invoice reference mismatch.");
        if (entity.Status == EventRegistrationStatus.CONFIRMED && entity.BillingInvoiceId == invoice)
            return;
        // A late invoice may be correlated to cancelled history, but never revives it.
        if (entity.Status is not (EventRegistrationStatus.PENDING_PAYMENT or EventRegistrationStatus.CANCELLED))
            throw new EventStateException();
        entity.BillingInvoiceId = invoice;
    }

    public static void CancelFailedPayment(EventRegistration entity, DateTimeOffset now)
    {
        if (entity.Status == EventRegistrationStatus.CANCELLED)
            return;
        if (entity.Status != EventRegistrationStatus.PENDING_PAYMENT)
            throw new EventStateException();
        entity.Status = EventRegistrationStatus.CANCELLED;
        entity.CancelledAt = now.ToUniversalTime();
    }

    public static void ConfirmVerifiedPayment(EventRegistration entity, Event e, Guid invoice, long occupied)
    {
        if (!e.PaymentRequired || invoice == Guid.Empty || entity.BillingInvoiceId != invoice)
            throw new EventStateException("Invoice reference mismatch.");
        if (entity.Status == EventRegistrationStatus.CONFIRMED)
            return;
        if (entity.Status != EventRegistrationStatus.PENDING_PAYMENT || e.Status is EventStatus.CANCELLING or EventStatus.CANCELLED or EventStatus.COMPLETED)
            throw new EventStateException();
        // PENDING_PAYMENT already reserves a seat. Confirmation cannot acquire another.
        if (e.Capacity is not null && occupied > e.Capacity)
            throw new EventStateException("Capacity invariant violated.");
        entity.Status = EventRegistrationStatus.CONFIRMED;
    }
}
