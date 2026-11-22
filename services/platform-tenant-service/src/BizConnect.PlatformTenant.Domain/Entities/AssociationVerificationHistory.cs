using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>Append-only status changes of a dossier.</summary>
/// <summary>Append-only status changes of a dossier.</summary>
public sealed class AssociationVerificationHistory
{
    public Guid HistoryId { get; set; }
    public Guid VerificationId { get; set; }
    public AssociationVerificationStatus? FromStatus { get; set; }
    public AssociationVerificationStatus ToStatus { get; set; }
    public string? Reason { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public Guid? ChangedByAccountId { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}
