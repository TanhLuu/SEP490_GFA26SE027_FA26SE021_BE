using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Domain.Entities;

public sealed class DeliveryAttempt
{
    public Guid DeliveryAttemptId { get; set; }
    public Guid NotificationRecipientId { get; set; }
    public NotificationChannel Channel { get; set; }
    public Guid? NotificationProviderId { get; set; }
    public int AttemptNo { get; set; }
    public DeliveryStatus Status { get; set; } = DeliveryStatus.PENDING;
    public string? ProviderMessageId { get; set; }
    public string? ErrorCode { get; set; }
    public DateTimeOffset AttemptedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
}
