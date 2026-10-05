using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Domain.Entities;

public sealed class NotificationSchedule
{
    public Guid NotificationScheduleId { get; set; }
    public Guid? TenantId { get; set; }
    public string TopicCode { get; set; } = "";
    public string SourceObjectType { get; set; } = "";
    public Guid SourceObjectId { get; set; }
    public DateTimeOffset ScheduledAt { get; set; }
    public ScheduleStatus Status { get; set; } = ScheduleStatus.SCHEDULED;
    public DateTimeOffset CreatedAt { get; set; }
}
