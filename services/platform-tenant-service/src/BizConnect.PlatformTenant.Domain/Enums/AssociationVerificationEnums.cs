namespace BizConnect.PlatformTenant.Domain.Enums;

/// <summary>INITIAL: the legal dossier sent before the first plan; REVERIFICATION: documents the platform asks for again.</summary>
public enum AssociationVerificationKind
{
    INITIAL,
    REVERIFICATION
}

/// <summary>
/// DRAFT: the association is preparing it; SUBMITTED: waiting for the platform; NEED_MORE_INFO: the platform asked for more.
/// APPROVED, REJECTED and CANCELLED are final.
/// </summary>
public enum AssociationVerificationStatus
{
    DRAFT,
    SUBMITTED,
    NEED_MORE_INFO,
    APPROVED,
    REJECTED,
    CANCELLED
}

/// <summary>What happens when a reverification is overdue: NOTICE only reminds, SUSPEND lets the platform suspend the association.</summary>
public enum AssociationVerificationSeverity
{
    NOTICE,
    SUSPEND
}
