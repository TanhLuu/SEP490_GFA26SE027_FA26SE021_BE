

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class AssociationRegistrationHistory
{
    public Guid AssociationRegistrationHistoryId { get; set; }
    public Guid AssociationRegistrationId { get; set; }
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = string.Empty;
    public Guid? ChangedByAccountId { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public AssociationRegistration Registration { get; set; } = null!;
}
