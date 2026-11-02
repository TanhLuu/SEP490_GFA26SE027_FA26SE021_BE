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
}
