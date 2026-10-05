using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Domain.Entities;

public sealed class NotificationPreference
{
    public Guid NotificationPreferenceId { get; set; }
    public Guid AccountId { get; set; }
    public Guid NotificationTopicId { get; set; }
    public NotificationChannel Channel { get; set; }
    // Mandatory-topic enforcement belongs to later delivery evaluation, not destructive preference rewriting.
    public bool IsEnabled { get; set; } = true;
    public DateTimeOffset UpdatedAt { get; set; }
}
