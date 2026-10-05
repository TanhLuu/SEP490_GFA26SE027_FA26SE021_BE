namespace BizConnect.Notification.Domain.Entities;

/// <summary>Delivery snapshot only; source services retain ownership of business state.</summary>
public sealed class Notification
{
    public Guid NotificationId { get; set; }
    // Account/Tenant/source identifiers remain logical external references, never cross-database FKs.
    public Guid? TenantId { get; set; }
    public Guid NotificationTopicId { get; set; }
    public string? TemplateCode { get; set; }
    public string? Title { get; set; }
    public string? Body { get; set; }
    public string SourceService { get; set; } = "";
    public Guid? SourceEventId { get; set; }
    public string? SourceObjectType { get; set; }
    public Guid? SourceObjectId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
