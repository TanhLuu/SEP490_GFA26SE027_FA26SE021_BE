using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.CheckIn;
public sealed class Attendance
{
    public Guid AttendanceId { get; set; }
    public Guid EventId { get; set; }
    public Guid RegistrationId { get; set; }
    public DateTimeOffset CheckedInAt { get; set; }
    public AttendanceMethod Method { get; set; }
    public Guid? CheckedInByAccountId { get; set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public Guid? RevokedByAccountId { get; private set; }
    public string? RevokeReason { get; private set; }

    public void Revoke(Guid accountId, DateTimeOffset now, string reason)
    {
        if (Method != AttendanceMethod.MANUAL || RevokedAt is not null)
            throw new Exceptions.EventStateException();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
            throw new Exceptions.InputValidationException("INVALID_REVOCATION_REASON", "reason");
        RevokedAt = now;
        RevokedByAccountId = accountId;
        RevokeReason = reason.Trim();
    }
}
