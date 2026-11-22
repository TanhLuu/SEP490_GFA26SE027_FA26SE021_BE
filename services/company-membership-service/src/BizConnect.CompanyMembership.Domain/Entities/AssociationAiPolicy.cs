namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class AssociationAiPolicy : IVersionedEntity
{
    public string ScopeKey { get; set; } = "";
    public Guid? TenantId { get; set; }
    public string Disclaimer { get; set; } = "";
    public string NoEvidenceMessage { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
