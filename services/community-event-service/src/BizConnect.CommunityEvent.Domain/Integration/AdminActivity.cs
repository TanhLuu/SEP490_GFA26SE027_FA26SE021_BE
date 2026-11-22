namespace BizConnect.CommunityEvent.Domain.Integration;

/// <summary>
/// One administrative change recorded for the audit log: who published, archived, restored, copied or deleted which
/// article of the association and when. Content is not copied here, so a deleted article leaves only this trace.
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
