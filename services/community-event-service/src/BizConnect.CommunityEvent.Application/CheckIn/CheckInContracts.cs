using System.Security.Cryptography;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.CheckIn;

namespace BizConnect.CommunityEvent.Application.CheckIn;

public static class CheckInSecrets
{
    private const string Prefix = "ceci1.";
    public static (string Token, byte[] Hash) Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return (Prefix + Convert.ToHexString(bytes), SHA256.HashData(bytes));
    }
    public static byte[] Hash(string token)
    {
        if (token is null || token.Length != 70 || !token.StartsWith(Prefix, StringComparison.Ordinal)) throw new ArgumentException("Invalid check-in request.");
        try { return SHA256.HashData(Convert.FromHexString(token[Prefix.Length..])); }
        catch (FormatException) { throw new ArgumentException("Invalid check-in request."); }
    }
}
public sealed record TokenReceipt(string Token, DateTimeOffset? ExpiresAt)
{
    public override string ToString() => "TokenReceipt { Token = [REDACTED] }";
}
public sealed record QrRequest(string Token)
{
    public override string ToString() => "QrRequest { Token = [REDACTED] }";
}
public sealed record CheckInReceipt(bool Accepted, DateTimeOffset CheckedInAt, bool Duplicate);
public sealed record OfflineRequest(Guid ClientOperationId, Guid RegistrationId, string DeviceId, DateTimeOffset ClientCheckedInAt);
public sealed record OfflineReceipt(Guid ClientOperationId, string Result, DateTimeOffset ReceivedAt);
public sealed record AttendanceDto(Guid AttendanceId, Guid EventId, Guid RegistrationId, DateTimeOffset CheckedInAt, string Method, Guid? CheckedInByAccountId)
{
    public static AttendanceDto From(Attendance a) => new(a.AttendanceId, a.EventId, a.RegistrationId, a.CheckedInAt, a.Method, a.CheckedInByAccountId);
}
public sealed record RegistrationCheckInDto(Guid RegistrationId, Guid AccountId, Guid CompanyId, string RegistrationStatus,
    bool CheckedIn, DateTimeOffset? CheckedInAt, string? Method, string? CompanyName = null, string? AccountName = null);
public interface ICheckInRepository
{
    Task<CheckInToken?> TokenAsync(byte[] hash, CancellationToken ct);
    Task<CheckInToken?> TokenByIdAsync(Guid registration, Guid tokenId, CancellationToken ct);
    Task RevokeAsync(Guid registration, DateTimeOffset now, CancellationToken ct);
    void AddToken(CheckInToken token);
    Task<Attendance?> AttendanceAsync(Guid eventId, Guid registration, CancellationToken ct);
    Task<(Attendance Attendance, bool Duplicate)> InsertAttendanceAsync(Attendance attendance, CancellationToken ct);
    Task<OfflineCheckInOperation?> OperationAsync(Guid id, CancellationToken ct);
    void AddOperation(OfflineCheckInOperation operation);
    Task<bool> RegistrationInTenantAsync(Guid tenant, Guid registration, CancellationToken ct);
    Task<PageResult<AttendanceDto>> ListAsync(Guid eventId, PageRequest page, string? method, CancellationToken ct);
    Task<PageResult<RegistrationCheckInDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, bool? checkedIn, Guid? account, Guid? company, CancellationToken ct);
}
