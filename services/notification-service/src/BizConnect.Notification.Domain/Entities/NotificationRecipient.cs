using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Domain.Entities;

public sealed class NotificationRecipient
{
    public Guid NotificationRecipientId { get; set; }
    public Guid NotificationId { get; set; }
    // A confidential invitation can precede IAM Account creation. Its address/token is never persisted here.
    public Guid? AccountId { get; set; }
    public RecipientStatus InAppStatus { get; set; } = RecipientStatus.UNREAD;
    public DateTimeOffset? ReadAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
