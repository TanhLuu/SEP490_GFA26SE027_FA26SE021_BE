namespace BizConnect.CommunityEvent.Domain.Events;

public sealed class EventRegistration
{
    private EventRegistration() { }
    public Guid RegistrationId { get; private set; }
    public Guid EventId { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid? MembershipId { get; private set; }
    public string Status { get; private set; } = null!;
    public DateTimeOffset RegisteredAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public Guid? BillingInvoiceId { get; private set; }
    public DateTimeOffset? HoldExpiresAt { get; private set; }
    public long Version { get; private set; }
    public static EventRegistration Create(Event e, Guid account, Guid company, Guid? membership,
        long occupied, DateTimeOffset now)
    {
        e.EnsureRegistrationOpen(now);
        if (account == Guid.Empty || company == Guid.Empty || membership == Guid.Empty || (e.Visibility == "MEMBERS_ONLY" && membership is null))
            throw new ArgumentException("Valid participant context required.");
        if (occupied < 0) throw new ArgumentException("Invalid capacity count.");
        var registration = new EventRegistration()
        {
            RegistrationId = Guid.NewGuid(),
            EventId = e.EventId,
            AccountId = account,
            CompanyId = company,
            MembershipId = e.Visibility == "MEMBERS_ONLY" ? membership : null,
            RegisteredAt = now.ToUniversalTime(),
            Status = e.Capacity is not null && occupied >= e.Capacity ? "WAITLISTED" : e.PaymentRequired ? "PENDING_PAYMENT" : "CONFIRMED"
        };
        if (registration.Status == "PENDING_PAYMENT") registration.HoldExpiresAt = HoldDeadline(e, now);
        return registration;
    }
    public static DateTimeOffset HoldDeadline(Event e, DateTimeOffset now) =>
        new[] { now.AddMinutes(15), e.RegistrationClosesAt ?? e.StartsAt, e.StartsAt }.Min().ToUniversalTime();
    public void Promote(Event e, long occupied, DateTimeOffset now)
    {
        e.EnsureRegistrationOpen(now);
        if (Status != "WAITLISTED" || e.Capacity is { } capacity && occupied >= capacity) throw new EventStateException();
        Status = e.PaymentRequired ? "PENDING_PAYMENT" : "CONFIRMED";
        HoldExpiresAt = e.PaymentRequired ? HoldDeadline(e, now) : null;
    }
    public void CheckVersion(long version)
    {
        if (version <= 0 || version != Version) throw new EventStateException("Stale registration version.");
    }
    public void Cancel(Event e, DateTimeOffset now)
    {
        e.EnsureCanCancelRegistration(now);
        if (Status is not ("CONFIRMED" or "PENDING_PAYMENT" or "WAITLISTED")) throw new EventStateException();
        Status = "CANCELLED"; CancelledAt = now.ToUniversalTime();
    }
    public void RecordInvoice(Guid invoice)
    {
        if (invoice == Guid.Empty) throw new ArgumentException("Invoice identifier required.");
        if (BillingInvoiceId is not null && BillingInvoiceId != invoice) throw new EventStateException("Invoice reference mismatch.");
        if (Status == "CONFIRMED" && BillingInvoiceId == invoice) return;
        // A late invoice may be correlated to cancelled history, but never revives it.
        if (Status is not ("PENDING_PAYMENT" or "CANCELLED")) throw new EventStateException();
        BillingInvoiceId = invoice;
    }
    public void CancelFailedPayment(DateTimeOffset now)
    {
        if (Status == "CANCELLED") return;
        if (Status != "PENDING_PAYMENT") throw new EventStateException();
        Status = "CANCELLED"; CancelledAt = now.ToUniversalTime();
    }
    public void ConfirmVerifiedPayment(Event e, Guid invoice, long occupied)
    {
        if (!e.PaymentRequired || invoice == Guid.Empty || BillingInvoiceId != invoice) throw new EventStateException("Invoice reference mismatch.");
        if (Status == "CONFIRMED") return;
        if (Status != "PENDING_PAYMENT" || e.Status is "CANCELLED" or "COMPLETED") throw new EventStateException();
        // PENDING_PAYMENT already reserves a seat. Confirmation cannot acquire another.
        if (e.Capacity is not null && occupied > e.Capacity) throw new EventStateException("Capacity invariant violated.");
        Status = "CONFIRMED";
    }
}
