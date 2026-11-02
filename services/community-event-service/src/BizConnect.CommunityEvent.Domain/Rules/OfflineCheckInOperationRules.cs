using BizConnect.CommunityEvent.Domain.CheckIn;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class OfflineCheckInOperationRules
{
    public static DateTimeOffset NormalizeTime(DateTimeOffset value) => new(value.UtcTicks / 10 * 10, TimeSpan.Zero);
    public static bool Matches(OfflineCheckInOperation entity, Guid eventId, Guid registration, string device, DateTimeOffset at) => entity.EventId == eventId && entity.RegistrationId == registration && entity.DeviceId == device && entity.ClientCheckedInAt == OfflineCheckInOperationRules.NormalizeTime(at);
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
            ClientCheckedInAt = OfflineCheckInOperationRules.NormalizeTime(at),
            ReceivedAt = OfflineCheckInOperationRules.NormalizeTime(received),
            Result = result
        };
    }
}
