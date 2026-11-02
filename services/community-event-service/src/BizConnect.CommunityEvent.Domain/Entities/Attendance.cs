using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Domain.CheckIn;
public sealed class Attendance
{
    private Attendance()
    {
    }

    public Guid AttendanceId { get; private set; }
    public Guid EventId { get; private set; }
    public Guid RegistrationId { get; private set; }
    public DateTimeOffset CheckedInAt { get; private set; }
    public AttendanceMethod Method { get; private set; }
    public Guid? CheckedInByAccountId { get; private set; }

    public static Attendance Create(Event e, EventRegistration r, DateTimeOffset at, AttendanceMethod method, Guid? staff = null)
    {
        if (!CheckInPolicy.Accepts(e, r, at))
            throw new EventStateException("Check-in is unavailable.");
        if (method is not (AttendanceMethod.QR or AttendanceMethod.MANUAL or AttendanceMethod.OFFLINE_SYNC) || (method == AttendanceMethod.MANUAL ? staff is null || staff == Guid.Empty : staff is not null))
            throw new ArgumentException("Invalid attendance method/actor.");
        return new()
        {
            AttendanceId = Guid.NewGuid(),
            EventId = e.EventId,
            RegistrationId = r.RegistrationId,
            CheckedInAt = at.ToUniversalTime(),
            Method = method,
            CheckedInByAccountId = staff
        };
    }
}
