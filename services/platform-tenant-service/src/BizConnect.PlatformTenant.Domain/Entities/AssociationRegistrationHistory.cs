using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class AssociationRegistrationHistory
{
    private AssociationRegistrationHistory()
    {
    }

    internal AssociationRegistrationHistory(
        Guid associationRegistrationId,
        AssociationRegistrationStatus? fromStatus,
        AssociationRegistrationStatus toStatus,
        string? reason,
        Guid? changedByAccountId,
        DateTimeOffset changedAt)
    {
        Guard.NotEmpty(associationRegistrationId, nameof(AssociationRegistrationId));
        if (changedByAccountId.HasValue)
        {
            Guard.NotEmpty(changedByAccountId.Value, nameof(ChangedByAccountId));
        }

        AssociationRegistrationHistoryId = Guid.NewGuid();
        AssociationRegistrationId = associationRegistrationId;
        FromStatus = fromStatus?.ToString();
        ToStatus = Guard.Defined(toStatus, nameof(ToStatus)).ToString();
        Reason = Guard.Optional(reason);
        ChangedByAccountId = changedByAccountId;
        ChangedAt = changedAt.ToUniversalTime();
    }

    public Guid AssociationRegistrationHistoryId { get; private set; }

    public Guid AssociationRegistrationId { get; private set; }

    public string? FromStatus { get; private set; }

    public string ToStatus { get; private set; } = string.Empty;

    public string? Reason { get; private set; }

    public Guid? ChangedByAccountId { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public AssociationRegistration Registration { get; private set; } = null!;
}
