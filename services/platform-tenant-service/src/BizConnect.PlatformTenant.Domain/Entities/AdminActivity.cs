namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>
/// One administrative change recorded for the audit log: who changed which platform setting and when
/// (platform plans, features and quotas, AI providers, models and policies). Content is not copied here.
/// </summary>
public sealed class AdminActivity
{
    public Guid AdminActivityId { get; set; }
    public Guid? TenantId { get; set; }
    public string Action { get; set; } = "";
    public string ResourceType { get; set; } = "";
    public Guid? ResourceId { get; set; }
    public Guid? ActorAccountId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
