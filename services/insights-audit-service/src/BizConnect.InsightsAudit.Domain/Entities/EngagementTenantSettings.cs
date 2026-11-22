namespace BizConnect.InsightsAudit.Domain.Entities;

/// <summary>An association's own choices for member classification: data sharing and alert sensitivity.</summary>
public sealed class EngagementTenantSettings
{
    public Guid TenantId { get; set; }
    /// <summary>Consent to pool this association's anonymised outcomes into the shared model's training data.</summary>
    public bool ShareForTraining { get; set; }
    /// <summary>The association's alert threshold; null follows the shared model's threshold.</summary>
    public decimal? Threshold { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedByAccountId { get; set; }
    public int Version { get; set; }
}
