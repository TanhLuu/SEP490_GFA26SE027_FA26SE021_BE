using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
namespace BizConnect.CommunityEvent.UnitTests.Common;
internal sealed class EventStore : IEventStore, IEventMutationStore, IEventRegistrationStore, IEventInboxStore
{
    internal Event SeedEvent(EventStatus status = EventStatus.DRAFT, bool paid = false)
    {
        var entity = TestData.Event(status, paid);
        Events.Add(entity);
        return entity;
    }

    internal EventRegistration SeedRegistration(Event entity, long occupied = 0)
    {
        var registration = TestData.Registration(entity, occupied);
        Registrations.Add(registration);
        return registration;
    }

    public List<Event> Events { get; } = [];
    public List<EventRegistration> Registrations { get; } = [];
    public List<InboxMessage> Inbox { get; } = [];
    public int Flushes { get; private set; }
    public int TenantLocks { get; private set; }
    public EventParticipantContext? LastParticipant { get; private set; }
    public string? LastView { get; private set; }
    private readonly HashSet<Event> changed = [];
    private Dictionary<Guid, (EventRegistrationStatus Status, Guid? Invoice, DateTimeOffset? Cancelled, DateTimeOffset? Hold, long Version)> original = [];
    public void Add(Event entity) { entity.Version = 1; Events.Add(entity); }
    public void MarkEventChanged(Event entity) => changed.Add(entity);
    public Task<Event?> FindAsync(Guid tenant, Guid id, CancellationToken ct) => Task.FromResult(Events.SingleOrDefault(e => e.TenantId == tenant && e.EventId == id));
    public int RegistrationCountReads { get; private set; }
    /// <summary>Check-ins recorded per event.</summary>
    public Dictionary<Guid, int> Attendance { get; } = [];
    public Task<bool> AwaitingOutcomeAsync(Guid tenant, Guid eventId, CancellationToken ct) => Task.FromResult(false);
    public void RecordOutcome(Event entity, string outcome, Guid? account, DateTimeOffset now) { }
    public Task<bool> AnyAttendanceAsync(Guid eventId, CancellationToken ct) => Task.FromResult(Attendance.GetValueOrDefault(eventId) > 0);
    public Task<EventRegistrationCounts> RegistrationCountsAsync(Guid tenant, Guid eventId, CancellationToken ct)
    {
        RegistrationCountReads++;
        var rows = Registrations.Where(r => r.EventId == eventId && Events.Any(e => e.TenantId == tenant && e.EventId == r.EventId)).ToArray();
        return Task.FromResult(new EventRegistrationCounts(
            rows.Count(r => r.Status == EventRegistrationStatus.CONFIRMED),
            rows.Count(r => r.Status == EventRegistrationStatus.PENDING_PAYMENT),
            rows.Count(r => r.Status == EventRegistrationStatus.WAITLISTED),
            Attendance.GetValueOrDefault(eventId)));
    }
    public Task<long> CountCreatedAsync(Guid tenant, DateTimeOffset from, DateTimeOffset until, CancellationToken ct) => Task.FromResult(Events.LongCount(e => e.TenantId == tenant && e.CreatedAt >= from && e.CreatedAt < until));
    public async Task<T> InTenantLockAsync<T>(Guid tenant, Func<CancellationToken, Task<T>> work, CancellationToken ct) { TenantLocks++; return await work(ct); }
    public async Task<T> InEventLockAsync<T>(Guid tenant, Guid id, Func<Event?, Task<T>> work, CancellationToken ct)
    {
        var e = await FindAsync(tenant, id, ct); var state = e is null ? default : (e.Status, e.Version, e.UpdatedAt);
        original = Registrations.ToDictionary(r => r.RegistrationId, r => (r.Status, r.BillingInvoiceId, r.CancelledAt, r.HoldExpiresAt, r.Version));
        var inboxCount = Inbox.Count;
        try { return await work(e); }
        catch
        {
            if (e is not null) (e.Status, e.Version, e.UpdatedAt) = state;
            Registrations.RemoveAll(r => !original.ContainsKey(r.RegistrationId));
            foreach (var r in Registrations) { var old = original[r.RegistrationId]; (r.Status, r.BillingInvoiceId, r.CancelledAt, r.HoldExpiresAt, r.Version) = old; }
            Inbox.RemoveRange(inboxCount, Inbox.Count - inboxCount); changed.Clear(); throw;
        }
    }
    public IReadOnlyList<EventRegistration> ChangedRegistrations(Guid eventId) => Registrations.Where(r => r.EventId == eventId && original.TryGetValue(r.RegistrationId, out var old) && old.Status != r.Status).ToArray();
    public Task FlushAsync(CancellationToken ct)
    {
        Flushes++; foreach (var e in changed) e.Version++; changed.Clear();
        foreach (var r in Registrations)
        {
            if (r.Version == 0) r.Version = 1;
            else if (original.TryGetValue(r.RegistrationId, out var old) && (old.Status != r.Status || old.Invoice != r.BillingInvoiceId)) r.Version++;
        }
        original = Registrations.ToDictionary(r => r.RegistrationId, r => (r.Status, r.BillingInvoiceId, r.CancelledAt, r.HoldExpiresAt, r.Version));
        return Task.CompletedTask;
    }
    public Task<PageResult<EventSummary>> ListAsync(Guid tenant, PageRequest page, EventParticipantContext? participant, CancellationToken ct, string? view = null, string? status = null)
    {
        LastParticipant = participant; LastView = view;
        var rows = Events.Where(e => e.TenantId == tenant && (status is null || e.Status.ToString() == status) && (participant is null || e.Status != EventStatus.DRAFT && (e.Visibility == ContentVisibility.PUBLIC || participant.MembershipActive && participant.MembershipId is not null))).ToArray();
        return Task.FromResult(new PageResult<EventSummary>(rows.Skip(page.Offset).Take(page.PageSize).Select(e => new EventSummary(e.EventId, e.Title, e.Visibility, e.Status, e.StartsAt, e.EndsAt, e.PaymentRequired)).ToArray(), rows.Length, page.Page, page.PageSize));
    }
    public Task<EventRegistration?> RegistrationAsync(Guid eventId, Guid account, CancellationToken ct) => Task.FromResult(Registrations.Where(r => r.EventId == eventId && r.AccountId == account).OrderBy(r => r.Status == EventRegistrationStatus.CANCELLED).ThenByDescending(r => r.RegisteredAt).FirstOrDefault());
    public Task<EventRegistration?> RegistrationByIdAsync(Guid eventId, Guid registration, CancellationToken ct) => Task.FromResult(Registrations.SingleOrDefault(r => r.EventId == eventId && r.RegistrationId == registration));
    public Task<IReadOnlyList<EventRegistration>> LifecycleRegistrationsAsync(Guid eventId, CancellationToken ct) => Task.FromResult<IReadOnlyList<EventRegistration>>(Registrations.Where(r => r.EventId == eventId).ToArray());
    public Task<IReadOnlyList<EventRegistration>> WaitingAsync(Guid eventId, int limit, CancellationToken ct) => Task.FromResult<IReadOnlyList<EventRegistration>>(Registrations.Where(r => r.EventId == eventId && r.Status == EventRegistrationStatus.WAITLISTED).OrderBy(r => r.RegisteredAt).ThenBy(r => r.RegistrationId).Take(limit).ToArray());
    public Task<long> OccupiedAsync(Guid eventId, CancellationToken ct) => Task.FromResult(Registrations.LongCount(r => r.EventId == eventId && r.Status is EventRegistrationStatus.CONFIRMED or EventRegistrationStatus.PENDING_PAYMENT));
    public void AddRegistration(EventRegistration registration) => Registrations.Add(registration);
    public Task<EventRegistration?> CommittedAsync(Guid tenant, EventRegistrationDto registration, CancellationToken ct) => Task.FromResult(Events.Any(e => e.TenantId == tenant && e.EventId == registration.EventId) ? Registrations.SingleOrDefault(r => r.RegistrationId == registration.RegistrationId && r.EventId == registration.EventId && r.AccountId == registration.AccountId && r.CompanyId == registration.CompanyId) : null);
    public Task<PageResult<EventRegistrationDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, CancellationToken ct)
    {
        var rows = Registrations.Where(r => r.EventId == eventId && (status is null || r.Status.ToString() == status)).ToArray();
        return Task.FromResult(new PageResult<EventRegistrationDto>(rows.Skip(page.Offset).Take(page.PageSize).Select(EventRegistrationDto.From).ToArray(), rows.Length, page.Page, page.PageSize));
    }
    public Task<InboxMessage?> FindInboxAsync(Guid messageId, CancellationToken ct) => Task.FromResult(Inbox.SingleOrDefault(m => m.EventId == messageId));
    public void AddInbox(InboxMessage message) { if (Inbox.Any(x => x.EventId == message.EventId)) throw new ConflictException(); Inbox.Add(message); }
}
internal sealed class EventBoundary : IEventParticipantBoundary, IEventQuotaPolicy, IEventBillingClient, IEventFeeInvoiceProvisioner
{
    public EventParticipantContext Participant { get; set; } = new(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true);
    public decimal? Limit { get; set; } = 10;
    public bool Configured { get; set; } = true;
    public Exception? Failure { get; set; }
    public EventInvoiceRef? Invoice { get; set; } = new(Guid.NewGuid(), "PENDING");
    public List<Guid> Cancellations { get; } = [];
    public List<Guid> EventCancellations { get; } = [];
    public List<Guid> Creations { get; } = [];
    public decimal? InvoicedAmount { get; private set; }
    public List<Guid> Provisions { get; } = [];
    public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) => Failure is null ? Task.FromResult(Participant) : Task.FromException<EventParticipantContext>(Failure);
    public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => Failure is null ? Task.FromResult(Limit) : Task.FromException<decimal?>(Failure);
    public Task CancelUnpaidAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, CancellationToken ct) { if (Failure is not null) return Task.FromException(Failure); Cancellations.AddRange(registrations); return Task.CompletedTask; }
    public Task CancelEventFeesAsync(Guid tenant, Guid eventId, IReadOnlyList<Guid> registrations, CancellationToken ct) { if (Failure is not null) return Task.FromException(Failure); EventCancellations.AddRange(registrations); return Task.CompletedTask; }
    public Task<EventInvoiceRef?> CreateInvoiceAsync(Guid tenant, Guid eventId, string eventTitle, Guid registration, Guid company, DateTimeOffset due, decimal amount, CancellationToken ct) { InvoicedAmount = amount; Creations.Add(registration); return Failure is null ? Task.FromResult(Invoice) : Task.FromException<EventInvoiceRef?>(Failure); }
    public Task<EventInvoiceRef?> InvoiceAsync(Guid tenant, Guid registration, CancellationToken ct) => Failure is null ? Task.FromResult(Invoice) : Task.FromException<EventInvoiceRef?>(Failure);
    public bool CanReceive { get; set; } = true;
    public Task<bool> CanReceiveAsync(Guid tenant, CancellationToken ct) => Task.FromResult(CanReceive);
    public Task<EventRegistrationDto> TryProvisionAsync(Guid tenantId, Guid requestId, EventRegistrationDto registration, CancellationToken ct) { Provisions.Add(requestId); return Task.FromResult(registration); }
}
internal sealed class ParticipantDirectory : IParticipantDirectory
{
    public List<ParticipantName> Names { get; } = [new(TestData.Membership, TestData.Company, "Business", TestData.Account, "Owner")];
    public Task<IReadOnlyList<Guid>> AssociationAdminsAsync(Guid tenant, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([TestData.Account]);
    public Task<IReadOnlyList<ParticipantName>> ReadAsync(Guid tenant, Guid[] memberships, Guid[] companies, CancellationToken ct) => Task.FromResult<IReadOnlyList<ParticipantName>>(Names.ToArray());
}
