using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.CheckIn;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class AttendanceRules
{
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
