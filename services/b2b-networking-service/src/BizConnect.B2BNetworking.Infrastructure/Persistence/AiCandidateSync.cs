namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

/// <summary>
/// Last AI candidate projection this service sent for an association member (B2B-side mirror of AI state,
/// used to send only changed profiles and to deactivate members that are no longer eligible).
/// No foreign key: a row must outlive its Company projection until the AI candidate is deactivated.
/// </summary>
public sealed class AiCandidateSync
{
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public string ProjectedVersion { get; set; } = "";
    public DateTimeOffset ProjectedAt { get; set; }
}
