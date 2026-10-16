using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.CheckIn;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;

public static class CheckInConstraints
{
    public static bool AttendanceDuplicate(DbUpdateException error) => Matches(error, "ux_attendances_event_registration", "attendances.event_id, attendances.registration_id");
    public static bool OperationDuplicate(DbUpdateException error) => Matches(error, "PK_offline_checkin_operations", "offline_checkin_operations.client_operation_id");
    private static bool Matches(DbUpdateException error, string constraint, string sqliteColumns) =>
        error.InnerException is PostgresException { SqlState: "23505" } pg ? pg.ConstraintName == constraint :
        error.InnerException is { } inner && inner.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" &&
        inner.GetType().GetProperty("SqliteExtendedErrorCode")?.GetValue(inner) is int code && code is 2067 or 1555 &&
        inner.Message.Contains("UNIQUE constraint failed: " + sqliteColumns + "'", StringComparison.Ordinal);
}
public sealed class CheckInRepository(CommunityEventDbContext db) : ICheckInRepository
{
    public Task<CheckInToken?> TokenAsync(byte[] hash, CancellationToken ct) => db.CheckInTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
    public Task<CheckInToken?> TokenByIdAsync(Guid registration, Guid tokenId, CancellationToken ct) =>
        db.CheckInTokens.SingleOrDefaultAsync(t => t.RegistrationId == registration && t.CheckInTokenId == tokenId, ct);
    public async Task RevokeAsync(Guid registration, DateTimeOffset now, CancellationToken ct) =>
        await db.CheckInTokens.Where(t => t.RegistrationId == registration && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, (DateTimeOffset?)now), ct);
    public void AddToken(CheckInToken token) => db.CheckInTokens.Add(token);
    public Task<Attendance?> AttendanceAsync(Guid eventId, Guid registration, CancellationToken ct) =>
        db.Attendances.AsNoTracking().SingleOrDefaultAsync(a => a.EventId == eventId && a.RegistrationId == registration, ct);
    public async Task<(Attendance Attendance, bool Duplicate)> InsertAttendanceAsync(Attendance attendance, CancellationToken ct)
    {
        var tx = db.Database.CurrentTransaction ?? throw new InvalidOperationException("Check-in transaction required.");
        await tx.CreateSavepointAsync("attendance_insert", ct);
        db.Attendances.Add(attendance);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (CheckInConstraints.AttendanceDuplicate(ex))
        {
            await tx.RollbackToSavepointAsync("attendance_insert", ct); db.Entry(attendance).State = EntityState.Detached;
            var existing = await AttendanceAsync(attendance.EventId, attendance.RegistrationId, ct);
            if (existing is null) throw;
            return (existing, true);
        }
        await tx.ReleaseSavepointAsync("attendance_insert", ct);
        return (attendance, false);
    }
    public Task<OfflineCheckInOperation?> OperationAsync(Guid id, CancellationToken ct) => db.OfflineCheckInOperations.AsNoTracking().SingleOrDefaultAsync(o => o.ClientOperationId == id, ct);
    public void AddOperation(OfflineCheckInOperation operation) => db.OfflineCheckInOperations.Add(operation);
    public Task<bool> RegistrationInTenantAsync(Guid tenant, Guid registration, CancellationToken ct) =>
        db.EventRegistrations.AnyAsync(r => r.RegistrationId == registration && db.Events.Any(e => e.EventId == r.EventId && e.TenantId == tenant), ct);
    public async Task<PageResult<AttendanceDto>> ListAsync(Guid eventId, PageRequest page, string? method, CancellationToken ct)
    {
        var query = db.Attendances.AsNoTracking().Where(a => a.EventId == eventId);
        if (method is not null) query = query.Where(a => a.Method == method);
        var count = await query.LongCountAsync(ct);
        var items = await query.OrderBy(a => a.CheckedInAt).ThenBy(a => a.AttendanceId).Skip(page.Offset).Take(page.PageSize)
            .Select(a => new AttendanceDto(a.AttendanceId, a.EventId, a.RegistrationId, a.CheckedInAt, a.Method, a.CheckedInByAccountId)).ToArrayAsync(ct);
        return new(items, count, page.Page, page.PageSize);
    }
    public async Task<PageResult<RegistrationCheckInDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, bool? checkedIn, Guid? account, Guid? company, CancellationToken ct)
    {
        var query = from r in db.EventRegistrations.AsNoTracking().Where(r => r.EventId == eventId)
                    join a in db.Attendances on new { r.EventId, r.RegistrationId } equals new { a.EventId, a.RegistrationId } into records
                    from a in records.DefaultIfEmpty()
                    select new { Registration = r, Attendance = a };
        if (status is not null) query = query.Where(x => x.Registration.Status == status);
        if (checkedIn is not null) query = query.Where(x => (x.Attendance != null) == checkedIn);
        if (account is not null) query = query.Where(x => x.Registration.AccountId == account);
        if (company is not null) query = query.Where(x => x.Registration.CompanyId == company);
        var count = await query.LongCountAsync(ct);
        var items = await query.OrderBy(x => x.Registration.RegistrationId).Skip(page.Offset).Take(page.PageSize)
            .Select(x => new RegistrationCheckInDto(x.Registration.RegistrationId, x.Registration.AccountId, x.Registration.CompanyId,
                x.Registration.Status, x.Attendance != null, x.Attendance == null ? null : x.Attendance.CheckedInAt,
                x.Attendance == null ? null : x.Attendance.Method, null, null)).ToArrayAsync(ct);
        return new(items, count, page.Page, page.PageSize);
    }
}
