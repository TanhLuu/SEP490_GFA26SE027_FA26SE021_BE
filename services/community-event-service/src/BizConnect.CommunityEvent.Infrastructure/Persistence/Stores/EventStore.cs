using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class EventStore(CommunityEventDbContext db, TimeProvider clock) : IEventStore, IEventMutationStore, IEventRegistrationStore, IEventInboxStore
{
    public void Add(Event entity) => db.Events.Add(entity);
    public Task<long> CountCreatedAsync(Guid tenant, DateTimeOffset from, DateTimeOffset until, CancellationToken ct) => db.Events.LongCountAsync(e => e.TenantId == tenant && e.CreatedAt >= from && e.CreatedAt < until, ct);
    public async Task<T> InTenantLockAsync<T>(Guid tenant, Func<CancellationToken, Task<T>> work, CancellationToken ct)
    {
        // A PostgreSQL waiter must count AFTER the preceding admission commits.
        await using var tx = await db.Database.BeginTransactionAsync(db.Database.IsNpgsql() ? System.Data.IsolationLevel.ReadCommitted : System.Data.IsolationLevel.Serializable, ct);
        if (db.Database.IsNpgsql())
        {
            var key = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(tenant.ToByteArray());
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})", ct);
        }

        var result = await work(ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<T> InEventLockAsync<T>(Guid tenant, Guid id, Func<Event?, Task<T>> work, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        Event? entity;
        if (db.Database.IsNpgsql())
            entity = await db.Events.FromSqlInterpolated($"SELECT * FROM events WHERE tenant_id = {tenant} AND event_id = {id} FOR UPDATE").SingleOrDefaultAsync(ct);
        else if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            entity = await db.Events.SingleOrDefaultAsync(e => e.TenantId == tenant && e.EventId == id, ct);
        else
            throw new NotSupportedException("A supported relational provider is required.");
        if (entity is not null)
        {
            // A reused integration scope must not validate a cached Event after obtaining its DB lock.
            await db.Entry(entity).ReloadAsync(ct);
            await db.Entry(entity).Collection(e => e.Schedule).LoadAsync(ct);
        }

        var result = await work(entity);
        await tx.CommitAsync(ct);
        return result;
    }

    public IReadOnlyList<EventRegistration> ChangedRegistrations(Guid eventId) => db.ChangeTracker.Entries<EventRegistration>().Where(x => x.State == EntityState.Modified && x.Entity.EventId == eventId && x.Property(r => r.Status).OriginalValue != x.Entity.Status).Select(x => x.Entity).ToArray();
    public Task FlushAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<IReadOnlyList<EventRegistration>> WaitingAsync(Guid eventId, int limit, CancellationToken ct) => await db.EventRegistrations.Where(r => r.EventId == eventId && r.Status == EventRegistrationStatus.WAITLISTED).OrderBy(r => r.RegisteredAt).ThenBy(r => r.RegistrationId).Take(limit).ToArrayAsync(ct);
    // Schedule-only edits must advance the aggregate token even with a fixed/coarse clock.
    public Task<bool> AnyAttendanceAsync(Guid eventId, CancellationToken ct) => db.Attendances.AsNoTracking().AnyAsync(a => a.EventId == eventId, ct);
    public void MarkEventChanged(Event e) => db.Entry(e).Property(x => x.UpdatedAt).IsModified = true;
    public Task<Event?> FindAsync(Guid tenant, Guid id, CancellationToken ct) => db.Events.AsNoTracking().Include(e => e.Schedule).SingleOrDefaultAsync(e => e.TenantId == tenant && e.EventId == id, ct);
    public async Task<EventRegistrationCounts> RegistrationCountsAsync(Guid tenant, Guid eventId, CancellationToken ct)
    {
        var query = from r in db.EventRegistrations.AsNoTracking()
                    join e in db.Events on r.EventId equals e.EventId
                    where e.TenantId == tenant && e.EventId == eventId
                    select r;
        var counts = await query.GroupBy(r => r.EventId).Select(g => new EventRegistrationCounts(
            g.Count(r => r.Status == EventRegistrationStatus.CONFIRMED),
            g.Count(r => r.Status == EventRegistrationStatus.PENDING_PAYMENT),
            g.Count(r => r.Status == EventRegistrationStatus.WAITLISTED), 0)).SingleOrDefaultAsync(ct) ?? new(0, 0, 0);
        return counts with { AttendedCount = await db.Attendances.AsNoTracking().CountAsync(a => a.EventId == eventId, ct) };
    }
    public Task<bool> AwaitingOutcomeAsync(Guid tenant, Guid eventId, CancellationToken ct) =>
        db.AdminActivities.AsNoTracking().AnyAsync(a => a.TenantId == tenant && a.ResourceId == eventId && a.Action == EventOutcomes.Pending
            && db.Events.Any(e => e.TenantId == tenant && e.EventId == eventId && e.Status == EventStatus.CLOSED), ct);
    public void RecordOutcome(Event entity, string outcome, Guid? account, DateTimeOffset now) => db.AdminActivities.Add(new AdminActivity
    {
        AdminActivityId = Guid.NewGuid(), TenantId = entity.TenantId, Action = outcome, ResourceType = "Event",
        ResourceId = entity.EventId, ActorAccountId = account, OccurredAt = now.ToUniversalTime()
    });
    public async Task<PageResult<EventSummary>> ListAsync(Guid tenant, PageRequest page, EventParticipantContext? participant, CancellationToken ct, string? view = null, string? status = null)
    {
        var query = db.Events.AsNoTracking().Where(e => e.TenantId == tenant);
        if (status is not null)
        {
            var parsed = EnumText.Parse<EventStatus>(status);
            query = query.Where(e => e.Status == parsed);
        }

        if (participant is not null)
            query = query.Where(e => e.Status != EventStatus.DRAFT && (e.Visibility == ContentVisibility.PUBLIC || (e.Visibility == ContentVisibility.MEMBERS_ONLY && participant.MembershipActive && participant.MembershipId != null)));
        var now = clock.GetUtcNow();
        var accountId = participant?.AccountId;
        if (view == "upcoming")
            // A participant is not offered an event that is being cancelled; organizers still see it.
            query = query.Where(e => e.EndsAt > now && e.Status != EventStatus.CANCELLED && (participant == null || e.Status != EventStatus.CANCELLING));
        if (participant is not null && view == "past")
            query = query.Where(e => e.EndsAt <= now || e.Status == EventStatus.CANCELLED);
        // "My registrations" lists what is still ahead (including an event being cancelled, so the company can follow it);
        // once an event ends it moves to "past".
        if (participant is not null && view == "registered")
            query = query.Where(e => e.EndsAt > now && e.Status != EventStatus.CANCELLED && db.EventRegistrations.Any(r => r.EventId == e.EventId && r.AccountId == participant.AccountId && r.Status != EventRegistrationStatus.CANCELLED));
        var total = await query.LongCountAsync(ct);
        // Past events are read newest first; everything else soonest first.
        var ordered = participant is not null && view == "past" ? query.OrderByDescending(e => e.StartsAt).ThenBy(e => e.EventId) : query.OrderBy(e => e.StartsAt).ThenBy(e => e.EventId);
        var items = await ordered.Skip(page.Offset).Take(page.PageSize).Select(e => new EventSummary(e.EventId, e.Title, e.Visibility, e.Status, e.StartsAt, e.EndsAt, e.PaymentRequired, e.VenueName, e.AddressText, accountId == null ? null : db.EventRegistrations.Where(r => r.EventId == e.EventId && r.AccountId == accountId).OrderBy(r => r.Status == EventRegistrationStatus.CANCELLED).ThenByDescending(r => r.RegisteredAt).ThenByDescending(r => r.RegistrationId).Select(r => (EventRegistrationStatus? )r.Status).FirstOrDefault(), e.Capacity, db.EventRegistrations.Count(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.CONFIRMED), e.FeeAmount, db.EventRegistrations.Count(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.WAITLISTED),
            db.EventRegistrations.Count(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.PENDING_PAYMENT), e.RegistrationOpensAt, e.RegistrationClosesAt,
            accountId == null ? null : db.Attendances.Where(a => a.EventId == e.EventId && db.EventRegistrations.Any(r => r.RegistrationId == a.RegistrationId && r.AccountId == accountId)).Select(a => (DateTimeOffset?)a.CheckedInAt).FirstOrDefault(), e.EventFormat,
            e.Status == EventStatus.CLOSED && db.AdminActivities.Any(a => a.TenantId == tenant && a.ResourceId == e.EventId && a.Action == EventOutcomes.Pending))).ToArrayAsync(ct);
        return new(items, total, page.Page, page.PageSize);
    }

    public Task<EventRegistration?> RegistrationAsync(Guid eventId, Guid account, CancellationToken ct) => db.EventRegistrations.Where(r => r.EventId == eventId && r.AccountId == account).OrderBy(r => r.Status == EventRegistrationStatus.CANCELLED).ThenByDescending(r => r.RegisteredAt).ThenByDescending(r => r.RegistrationId).FirstOrDefaultAsync(ct);
    public Task<EventRegistration?> RegistrationByIdAsync(Guid eventId, Guid registration, CancellationToken ct) => db.EventRegistrations.SingleOrDefaultAsync(r => r.EventId == eventId && r.RegistrationId == registration, ct);
    public async Task<IReadOnlyList<EventRegistration>> LifecycleRegistrationsAsync(Guid eventId, CancellationToken ct) => await db.EventRegistrations.Where(r => r.EventId == eventId).OrderBy(r => r.RegisteredAt).ThenBy(r => r.RegistrationId).ToArrayAsync(ct);
    public Task<long> OccupiedAsync(Guid eventId, CancellationToken ct) => db.EventRegistrations.LongCountAsync(r => r.EventId == eventId && (r.Status == EventRegistrationStatus.CONFIRMED || r.Status == EventRegistrationStatus.PENDING_PAYMENT), ct);
    public void AddRegistration(EventRegistration registration) => db.EventRegistrations.Add(registration);
    public async Task<PageResult<EventRegistrationDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, CancellationToken ct)
    {
        var query = db.EventRegistrations.AsNoTracking().Where(r => r.EventId == eventId);
        if (status is not null)
        {
            var parsed = EnumText.Parse<EventRegistrationStatus>(status);
            query = query.Where(r => r.Status == parsed);
        }

        var total = await query.LongCountAsync(ct);
        var items = await query.OrderBy(r => r.RegisteredAt).ThenBy(r => r.RegistrationId).Skip(page.Offset).Take(page.PageSize).Select(r => new EventRegistrationDto(r.RegistrationId, r.EventId, r.AccountId, r.CompanyId, r.MembershipId, r.Status, r.RegisteredAt, r.CancelledAt, r.BillingInvoiceId, r.Version, r.HoldExpiresAt, null, null, null)).ToArrayAsync(ct);
        return new(items, total, page.Page, page.PageSize);
    }

    // A valid Billing delivery always locks its owning Event before receipt inspection/insertion.
    // Same delivery ID is additionally guarded by the existing Inbox PK. Receipt + mutation commit atomically.
    public Task<InboxMessage?> FindInboxAsync(Guid messageId, CancellationToken ct) => db.InboxMessages.SingleOrDefaultAsync(m => m.EventId == messageId, ct);
    public void AddInbox(InboxMessage message) => db.InboxMessages.Add(message);
    public Task<EventRegistration?> CommittedAsync(Guid tenant, EventRegistrationDto registration, CancellationToken ct) => (
        from r in db.EventRegistrations.AsNoTracking()join e in db.Events.AsNoTracking()on r.EventId equals e.EventId
        where e.TenantId == tenant && r.EventId == registration.EventId && r.RegistrationId == registration.RegistrationId && r.AccountId == registration.AccountId && r.CompanyId == registration.CompanyId
        select r).SingleOrDefaultAsync(ct);
}
