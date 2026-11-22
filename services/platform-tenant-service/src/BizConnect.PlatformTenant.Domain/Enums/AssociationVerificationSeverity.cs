namespace BizConnect.PlatformTenant.Domain.Enums;

/// <summary>What happens when a reverification is overdue: NOTICE only reminds, SUSPEND lets the platform suspend the association.</summary>
public enum AssociationVerificationSeverity
{
    NOTICE,
    SUSPEND
}
