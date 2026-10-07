using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;

public sealed class EventRepository(CommunityEventDbContext db) : IEventRepository
{
    // Schedule-only edits must advance the aggregate token even with a fixed/coarse clock.
    public void MarkEventChanged(Event e) => db.Entry(e).Property(x => x.UpdatedAt).IsModified = true;
    public async Task CreateAsync(Event e, CancellationToken ct)
    {
        db.Events.Add(e); await db.SaveChangesAsync(ct);
    }
    public Task<Event?> FindAsync(Guid tenant, Guid id, CancellationToken ct) =>
        db.Events.AsNoTracking().Include(e => e.Schedule).SingleOrDefaultAsync(e => e.TenantId == tenant && e.EventId == id, ct);
    public async Task<T> WithLockedAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        Event? e;
        if (db.Database.IsNpgsql())
            e = await db.Events.FromSqlInterpolated($"SELECT * FROM events WHERE tenant_id = {tenant} AND event_id = {id} FOR UPDATE").SingleOrDefaultAsync(ct);
        else if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            e = await db.Events.SingleOrDefaultAsync(e => e.TenantId == tenant && e.EventId == id, ct);
        else throw new NotSupportedException("A supported relational provider is required.");
        if (e is null) throw new NotFoundException();
        // A reused integration scope must not validate a cached Event after obtaining its DB lock.
        await db.Entry(e).ReloadAsync(ct);
        await db.Entry(e).Collection(e => e.Schedule).LoadAsync(ct);
        var result = await action(e);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (CheckInConstraints.OperationDuplicate(ex)) { throw new ConflictException(); }
        await transaction.CommitAsync(ct);
        return result;
    }
    public async Task<PageResult<EventSummary>> ListAsync(Guid tenant, PageRequest page, EventParticipantContext? participant, CancellationToken ct)
    {
        var query = db.Events.AsNoTracking().Where(e => e.TenantId == tenant);
        if (participant is not null)
            query = query.Where(e => e.Status != "DRAFT" && (e.Visibility == "PUBLIC" ||
                (e.Visibility == "MEMBERS_ONLY" && participant.MembershipActive && participant.MembershipId != null)));
        var total = await query.LongCountAsync(ct);
        var items = await query.OrderBy(e => e.StartsAt).ThenBy(e => e.EventId).Skip(page.Offset).Take(page.PageSize)
            .Select(e => new EventSummary(e.EventId, e.Title, e.Visibility, e.Status, e.StartsAt, e.EndsAt, e.PaymentRequired)).ToArrayAsync(ct);
        return new(items, total, page.Page, page.PageSize);
    }
    public Task<EventRegistration?> RegistrationAsync(Guid eventId, Guid account, CancellationToken ct) =>
        db.EventRegistrations.SingleOrDefaultAsync(r => r.EventId == eventId && r.AccountId == account, ct);
    public Task<EventRegistration?> RegistrationByIdAsync(Guid eventId, Guid registration, CancellationToken ct) =>
        db.EventRegistrations.SingleOrDefaultAsync(r => r.EventId == eventId && r.RegistrationId == registration, ct);
    public Task<long> OccupiedAsync(Guid eventId, CancellationToken ct) =>
        db.EventRegistrations.LongCountAsync(r => r.EventId == eventId && (r.Status == "CONFIRMED" || r.Status == "PENDING_PAYMENT"), ct);
    public void AddRegistration(EventRegistration registration) => db.EventRegistrations.Add(registration);
    public async Task<PageResult<EventRegistrationDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, CancellationToken ct)
    {
        var query = db.EventRegistrations.AsNoTracking().Where(r => r.EventId == eventId);
        if (status is not null) query = query.Where(r => r.Status == status);
        var total = await query.LongCountAsync(ct);
        var items = await query.OrderBy(r => r.RegisteredAt).ThenBy(r => r.RegistrationId).Skip(page.Offset).Take(page.PageSize)
            .Select(r => new EventRegistrationDto(r.RegistrationId, r.EventId, r.AccountId, r.CompanyId, r.MembershipId,
                r.Status, r.RegisteredAt, r.CancelledAt, r.BillingInvoiceId, r.Version)).ToArrayAsync(ct);
        return new(items, total, page.Page, page.PageSize);
    }
    // A valid Billing delivery always locks its owning Event before receipt inspection/insertion.
    // Same delivery ID is additionally guarded by the existing Inbox PK. Receipt + mutation commit atomically.
    public Task<InboxMessage?> FindInboxAsync(Guid messageId, CancellationToken ct) => db.InboxMessages.SingleOrDefaultAsync(m => m.EventId == messageId, ct);
    public void AddInbox(InboxMessage message) => db.InboxMessages.Add(message);
}
