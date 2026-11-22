using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class AssociationVerificationStatusRules
{
    public static bool IsOpen(this AssociationVerification associationVerification) => associationVerification.Status is AssociationVerificationStatus.DRAFT or AssociationVerificationStatus.SUBMITTED
        or AssociationVerificationStatus.NEED_MORE_INFO;
    public static bool IsEditable(this AssociationVerification associationVerification) => associationVerification.Status is AssociationVerificationStatus.DRAFT or AssociationVerificationStatus.NEED_MORE_INFO;
    public static bool IsOverdue(this AssociationVerification associationVerification, DateTimeOffset now) => associationVerification.IsEditable() && associationVerification.DueAt is { } due && due <= now;
    public static bool RestoreOwnedSuspension(this AssociationVerification associationVerification, Tenant tenant, Guid actor, string reason, DateTimeOffset now)
    {
        if (!associationVerification.SuspendedByCase || tenant.TenantId != associationVerification.TenantId || tenant.Status != TenantStatus.SUSPENDED) return false;
        tenant.Restore(actor, reason, now);
        associationVerification.SuspendedByCase = false;
        return true;
    }
}
