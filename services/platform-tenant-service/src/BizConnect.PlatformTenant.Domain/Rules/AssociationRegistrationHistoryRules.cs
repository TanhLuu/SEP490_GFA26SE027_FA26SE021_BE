
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class AssociationRegistrationHistoryRules
{
    internal static AssociationRegistrationHistory New(
        Guid associationRegistrationId,
        AssociationRegistrationStatus? fromStatus,
        AssociationRegistrationStatus toStatus,
        Guid? changedByAccountId,
        DateTimeOffset changedAt)
    {
        var created = new AssociationRegistrationHistory();
        created.InitializeNew(associationRegistrationId, fromStatus, toStatus, changedByAccountId, changedAt);
        return created;
    }
    private static void InitializeNew(this AssociationRegistrationHistory associationRegistrationHistory, 
        Guid associationRegistrationId,
        AssociationRegistrationStatus? fromStatus,
        AssociationRegistrationStatus toStatus,
        Guid? changedByAccountId,
        DateTimeOffset changedAt)
    {
        Guard.NotEmpty(associationRegistrationId, nameof(associationRegistrationHistory.AssociationRegistrationId));
        if (changedByAccountId.HasValue)
        {
            Guard.NotEmpty(changedByAccountId.Value, nameof(associationRegistrationHistory.ChangedByAccountId));
        }

        associationRegistrationHistory.AssociationRegistrationHistoryId = Guid.NewGuid();
        associationRegistrationHistory.AssociationRegistrationId = associationRegistrationId;
        associationRegistrationHistory.FromStatus = fromStatus?.ToString();
        associationRegistrationHistory.ToStatus = Guard.Defined(toStatus, nameof(associationRegistrationHistory.ToStatus)).ToString();
        associationRegistrationHistory.ChangedByAccountId = changedByAccountId;
        associationRegistrationHistory.ChangedAt = changedAt.ToUniversalTime();
    }
}
