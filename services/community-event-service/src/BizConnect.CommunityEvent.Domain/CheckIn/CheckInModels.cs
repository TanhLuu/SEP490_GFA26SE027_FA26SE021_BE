using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Domain.CheckIn;

public static class CheckInPolicy
{
    public static bool Eligible(Event e, EventRegistration r) => r.EventId == e.EventId && r.Status == EventRegistrationStatus.CONFIRMED && e.Status is EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED;
    public static bool InWindow(Event e, DateTimeOffset time) => e.StartsAt <= time && time <= e.EndsAt;
    public static bool Accepts(Event e, EventRegistration r, DateTimeOffset time) => Eligible(e, r) && InWindow(e, time);
}

public sealed class Attendance
{
    private Attendance() { }
    public Guid AttendanceId { get; private set; }
    public Guid EventId { get; private set; }
    public Guid RegistrationId { get; private set; }
    public DateTimeOffset CheckedInAt { get; private set; }
    public AttendanceMethod Method { get; private set; }
    public Guid? CheckedInByAccountId { get; private set; }
    public static Attendance Create(Event e, EventRegistration r, DateTimeOffset at, AttendanceMethod method, Guid? staff = null)
    {
        if (!CheckInPolicy.Accepts(e, r, at)) throw new EventStateException("Check-in is unavailable.");
        if (method is not (AttendanceMethod.QR or AttendanceMethod.MANUAL or AttendanceMethod.OFFLINE_SYNC) ||
            (method == AttendanceMethod.MANUAL ? staff is null || staff == Guid.Empty : staff is not null)) throw new ArgumentException("Invalid attendance method/actor.");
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

public sealed class OfflineCheckInOperation
{
    private OfflineCheckInOperation() { }
    public Guid ClientOperationId { get; private set; }
    public Guid EventId { get; private set; }
    public Guid RegistrationId { get; private set; }
    public string DeviceId { get; private set; } = null!;
    public DateTimeOffset ClientCheckedInAt { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public string Result { get; private set; } = null!;
    public static DateTimeOffset NormalizeTime(DateTimeOffset value) => new(value.UtcTicks / 10 * 10, TimeSpan.Zero);
    public bool Matches(Guid eventId, Guid registration, string device, DateTimeOffset at) =>
        EventId == eventId && RegistrationId == registration && DeviceId == device && ClientCheckedInAt == NormalizeTime(at);
    public static OfflineCheckInOperation Create(Guid id, Guid eventId, Guid registration, string device, DateTimeOffset at, DateTimeOffset received, string result)
    {
        if (id == Guid.Empty || eventId == Guid.Empty || registration == Guid.Empty || device is null || device.Length > 150 ||
            result is not ("ACCEPTED" or "DUPLICATE" or "REJECTED")) throw new ArgumentException("Invalid offline operation.");
        return new()
        {
            ClientOperationId = id,
            EventId = eventId,
            RegistrationId = registration,
            DeviceId = device,
            ClientCheckedInAt = NormalizeTime(at),
            ReceivedAt = NormalizeTime(received),
            Result = result
        };
    }
}
