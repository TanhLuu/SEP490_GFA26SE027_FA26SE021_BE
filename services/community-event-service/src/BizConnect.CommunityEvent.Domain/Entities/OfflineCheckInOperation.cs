using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Domain.CheckIn;
public sealed class OfflineCheckInOperation
{
    private OfflineCheckInOperation()
    {
    }

    public Guid ClientOperationId { get; private set; }
    public Guid EventId { get; private set; }
    public Guid RegistrationId { get; private set; }
    public string DeviceId { get; private set; } = null!;
    public DateTimeOffset ClientCheckedInAt { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public string Result { get; private set; } = null!;

    public static DateTimeOffset NormalizeTime(DateTimeOffset value) => new(value.UtcTicks / 10 * 10, TimeSpan.Zero);
    public bool Matches(Guid eventId, Guid registration, string device, DateTimeOffset at) => EventId == eventId && RegistrationId == registration && DeviceId == device && ClientCheckedInAt == NormalizeTime(at);
    public static OfflineCheckInOperation Create(Guid id, Guid eventId, Guid registration, string device, DateTimeOffset at, DateTimeOffset received, string result)
    {
        if (id == Guid.Empty || eventId == Guid.Empty || registration == Guid.Empty || device is null || device.Length > 150 || result is not ("ACCEPTED" or "DUPLICATE" or "REJECTED"))
            throw new ArgumentException("Invalid offline operation.");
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
