using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.CheckIn;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn;
public sealed record CheckInReceipt(bool Accepted, DateTimeOffset CheckedInAt, bool Duplicate);
public sealed record OfflineRequest(Guid ClientOperationId, Guid RegistrationId, string DeviceId, DateTimeOffset ClientCheckedInAt);
public sealed record OfflineReceipt(Guid ClientOperationId, string Result, DateTimeOffset ReceivedAt);
public sealed record AttendanceDto(Guid AttendanceId, Guid EventId, Guid RegistrationId, DateTimeOffset CheckedInAt, AttendanceMethod Method, Guid? CheckedInByAccountId)
{
    public static AttendanceDto From(Attendance a) => new(a.AttendanceId, a.EventId, a.RegistrationId, a.CheckedInAt, a.Method, a.CheckedInByAccountId);
}

public sealed record RegistrationCheckInDto(Guid RegistrationId, Guid AccountId, Guid CompanyId, EventRegistrationStatus RegistrationStatus, bool CheckedIn, DateTimeOffset? CheckedInAt, AttendanceMethod? Method, string? CompanyName = null, string? AccountName = null);
public interface ICheckInStore
{
    Task<Attendance?> AttendanceAsync(Guid eventId, Guid registration, CancellationToken ct);
    Task<(Attendance Attendance, bool Duplicate)> InsertAttendanceAsync(Attendance attendance, CancellationToken ct);
    Task<OfflineCheckInOperation?> OperationAsync(Guid id, CancellationToken ct);
    void AddOperation(OfflineCheckInOperation operation);
    Task<bool> RegistrationInTenantAsync(Guid tenant, Guid registration, CancellationToken ct);
    Task<PageResult<AttendanceDto>> ListAsync(Guid eventId, PageRequest page, string? method, CancellationToken ct);
    Task<PageResult<RegistrationCheckInDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, bool? checkedIn, Guid? account, Guid? company, CancellationToken ct);
}

/// <summary>Signing key of the rotating event venue QR; null when venue check-in is not configured.</summary>
public interface IVenueCodeKey
{
    byte[]? Key { get; }
}

public sealed class UnavailableVenueCodeKey : IVenueCodeKey
{
    public byte[]? Key => null;
}

public sealed record VenueCodeDto(string Code, DateTimeOffset ExpiresAt, int RefreshAfterSeconds)
{
    public override string ToString() => "VenueCodeDto { Code = [REDACTED] }";
}

public sealed record VenueCheckInRequest(string Code)
{
    public override string ToString() => "VenueCheckInRequest { Code = [REDACTED] }";
}
