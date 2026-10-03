using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Domain.Entities;

public sealed class NotificationTopic
{
    public Guid NotificationTopicId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsMandatory { get; set; }
    public CatalogStatus Status { get; set; } = CatalogStatus.ACTIVE;
}
