using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Domain.Entities;

/// <summary>Provider capability metadata; operational SMTP values belong only to EmailConfiguration.</summary>
public sealed class NotificationProvider
{
    public Guid NotificationProviderId { get; set; }
    public string ProviderCode { get; set; } = "";
    public NotificationChannel Channel { get; set; }
    public string Name { get; set; } = "";
    public CatalogStatus Status { get; set; } = CatalogStatus.INACTIVE;
}
