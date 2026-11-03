using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Domain.CheckIn;
namespace BizConnect.CommunityEvent.UnitTests.Common;
internal sealed class VenueKey : IVenueCodeKey
{
    public byte[]? Key { get; set; } = Enumerable.Range(1, 32).Select(x => (byte)x).ToArray();
}
internal sealed class CheckInStore(EventStore events) : ICheckInStore
{
    public List<Attendance> Attendance { get; } = [];
    public List<OfflineCheckInOperation> Operations { get; } = [];
    public Task<Attendance?> AttendanceAsync(Guid eventId, Guid registration, CancellationToken ct) => Task.FromResult(Attendance.SingleOrDefault(a => a.EventId == eventId && a.RegistrationId == registration));
    public Task<(Attendance Attendance, bool Duplicate)> InsertAttendanceAsync(Attendance attendance, CancellationToken ct)
    {
        var existing = Attendance.SingleOrDefault(a => a.EventId == attendance.EventId && a.RegistrationId == attendance.RegistrationId);
        if (existing is not null) return Task.FromResult((existing, true)); Attendance.Add(attendance); return Task.FromResult((attendance, false));
    }
    public Task<OfflineCheckInOperation?> OperationAsync(Guid id, CancellationToken ct) => Task.FromResult(Operations.SingleOrDefault(o => o.ClientOperationId == id));
    public void AddOperation(OfflineCheckInOperation operation) { if (Operations.Any(o => o.ClientOperationId == operation.ClientOperationId)) throw new ConflictException(); Operations.Add(operation); }
    public Task<bool> RegistrationInTenantAsync(Guid tenant, Guid registration, CancellationToken ct) => Task.FromResult(events.Registrations.Any(r => r.RegistrationId == registration && events.Events.Any(e => e.EventId == r.EventId && e.TenantId == tenant)));
    public Task<PageResult<AttendanceDto>> ListAsync(Guid eventId, PageRequest page, string? method, CancellationToken ct)
    {
        var rows = Attendance.Where(a => a.EventId == eventId && (method is null || a.Method.ToString() == method)).ToArray();
        return Task.FromResult(new PageResult<AttendanceDto>(rows.Skip(page.Offset).Take(page.PageSize).Select(AttendanceDto.From).ToArray(), rows.Length, page.Page, page.PageSize));
    }
    public Task<PageResult<RegistrationCheckInDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, bool? checkedIn, Guid? account, Guid? company, CancellationToken ct)
    {
        var rows = events.Registrations.Where(r => r.EventId == eventId && (status is null || r.Status.ToString() == status) && (account is null || r.AccountId == account) && (company is null || r.CompanyId == company)).Select(r => { var a = Attendance.SingleOrDefault(a => a.EventId == eventId && a.RegistrationId == r.RegistrationId); return new RegistrationCheckInDto(r.RegistrationId, r.AccountId, r.CompanyId, r.Status, a is not null, a?.CheckedInAt, a?.Method); }).Where(r => checkedIn is null || r.CheckedIn == checkedIn).ToArray();
        return Task.FromResult(new PageResult<RegistrationCheckInDto>(rows.Skip(page.Offset).Take(page.PageSize).ToArray(), rows.Length, page.Page, page.PageSize));
    }
}
