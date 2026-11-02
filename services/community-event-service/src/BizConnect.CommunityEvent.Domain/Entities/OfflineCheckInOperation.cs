namespace BizConnect.CommunityEvent.Domain.CheckIn;
public sealed class OfflineCheckInOperation
{
    public Guid ClientOperationId { get; set; }
    public Guid EventId { get; set; }
    public Guid RegistrationId { get; set; }
    public string DeviceId { get; set; } = null!;
    public DateTimeOffset ClientCheckedInAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public string Result { get; set; } = null!;
}
