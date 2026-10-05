using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Domain.Entities;

public sealed class NotificationTemplateVersion
{
    public Guid TemplateVersionId { get; set; }
    public Guid NotificationTemplateId { get; set; }
    public int VersionNo { get; set; }
    public NotificationChannel Channel { get; set; }
    public string Locale { get; set; } = "";
    public string? SubjectTemplate { get; set; }
    public string BodyTemplate { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
}
