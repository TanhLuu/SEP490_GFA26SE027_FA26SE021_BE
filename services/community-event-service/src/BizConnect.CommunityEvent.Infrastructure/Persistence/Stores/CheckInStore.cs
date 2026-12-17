using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.CheckIn;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public static class CheckInConstraints
{
    public static bool AttendanceDuplicate(DbUpdateException error) => Matches(error, "ux_attendances_event_registration", "attendances.event_id, attendances.registration_id");
    private static bool Matches(DbUpdateException error, string constraint, string sqliteColumns) => error.InnerException is PostgresException { SqlState: "23505" } pg ? pg.ConstraintName == constraint : error.InnerException is { } inner && inner.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" && inner.GetType().GetProperty("SqliteExtendedErrorCode")?.GetValue(inner)is int code && code is 2067 or 1555 && inner.Message.Contains("UNIQUE constraint failed: " + sqliteColumns + "'", StringComparison.Ordinal);
}

public sealed class CheckInStore(CommunityEventDbContext db, ICurrentActor actor) : ICheckInStore
{
    public Task<Attendance?> AttendanceAsync(Guid eventId, Guid registration, CancellationToken ct) => db.Attendances.SingleOrDefaultAsync(a => a.EventId == eventId && a.RegistrationId == registration, ct);
    public async Task<(Attendance Attendance, bool Duplicate)> InsertAttendanceAsync(Attendance attendance, CancellationToken ct)
    {
        var tx = db.Database.CurrentTransaction ?? throw new InvalidOperationException("Check-in transaction required.");
        await tx.CreateSavepointAsync("attendance_insert", ct);
        db.Attendances.Add(attendance);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)when (CheckInConstraints.AttendanceDuplicate(ex))
        {
            await tx.RollbackToSavepointAsync("attendance_insert", ct);
            db.Entry(attendance).State = EntityState.Detached;
            var existing = await AttendanceAsync(attendance.EventId, attendance.RegistrationId, ct);
            if (existing is null)
                throw;
            return (existing, true);
        }

        await tx.ReleaseSavepointAsync("attendance_insert", ct);
        return (attendance, false);
    }

    public async Task<PageResult<AttendanceDto>> ListAsync(Guid eventId, PageRequest page, string? method, CancellationToken ct)
    {
        var query = db.Attendances.AsNoTracking().Where(a => a.EventId == eventId);
        if (method is not null)
        {
            var parsed = EnumText.Parse<AttendanceMethod>(method);
            query = query.Where(a => a.Method == parsed);
        }

        var count = await query.LongCountAsync(ct);
        var items = await query.OrderBy(a => a.CheckedInAt).ThenBy(a => a.AttendanceId).Skip(page.Offset).Take(page.PageSize).Select(a => new AttendanceDto(a.AttendanceId, a.EventId, a.RegistrationId, a.CheckedInAt, a.Method, a.CheckedInByAccountId)).ToArrayAsync(ct);
        return new(items, count, page.Page, page.PageSize);
    }

    public async Task<PageResult<RegistrationCheckInDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, bool? checkedIn, Guid? account, Guid? company, CancellationToken ct)
    {
        var query =
            from r in db.EventRegistrations.AsNoTracking().Where(r => r.EventId == eventId)join a in db.Attendances on new
            {
                r.EventId,
                r.RegistrationId
            }

            equals new
            {
                a.EventId,
                a.RegistrationId
            }

            into records
            from a in records.DefaultIfEmpty()select new
            {
                Registration = r,
                Attendance = a
            };
        if (status is not null)
        {
            var parsed = EnumText.Parse<EventRegistrationStatus>(status);
            query = query.Where(x => x.Registration.Status == parsed);
        }

        if (checkedIn is not null)
            query = query.Where(x => (x.Attendance != null) == checkedIn);
        if (account is not null)
            query = query.Where(x => x.Registration.AccountId == account);
        if (company is not null)
            query = query.Where(x => x.Registration.CompanyId == company);
        var count = await query.LongCountAsync(ct);
        // Registration order, so the waitlist reads in the order it is served (first come, first promoted).
        var items = await query.OrderBy(x => x.Registration.RegisteredAt).ThenBy(x => x.Registration.RegistrationId).Skip(page.Offset).Take(page.PageSize).Select(x => new RegistrationCheckInDto(x.Registration.RegistrationId, x.Registration.AccountId, x.Registration.CompanyId, x.Registration.Status, x.Attendance != null, x.Attendance == null ? null : x.Attendance.CheckedInAt, x.Attendance == null ? null : x.Attendance.Method, null, null, x.Attendance == null ? null : x.Attendance.AttendanceId, null)).ToArrayAsync(ct);

        if (actor.Role == "ASSOCIATION_ADMIN" && items.Length > 0)
        {
            var ids = items.Select(x => x.RegistrationId).ToArray();
            var revoked = await db.Attendances.IgnoreQueryFilters().AsNoTracking()
                .Where(a => a.EventId == eventId && ids.Contains(a.RegistrationId) && a.RevokedAt != null)
                .OrderByDescending(a => a.RevokedAt)
                .Select(a => new { a.RegistrationId, Entry = new RevokedCheckInDto(a.CheckedInAt, a.RevokedAt!.Value, a.RevokeReason!) })
                .ToArrayAsync(ct);
            var history = revoked.ToLookup(x => x.RegistrationId, x => x.Entry);
            items = items.Select(x => x with { Revocations = history[x.RegistrationId].ToArray() }).ToArray();
        }
        return new(items, count, page.Page, page.PageSize);
    }
}
