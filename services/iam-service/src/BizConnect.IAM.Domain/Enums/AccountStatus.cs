namespace BizConnect.IAM.Domain.Enums;

public enum AccountStatus
{
    PENDING_VERIFICATION,
    ACTIVE,
    // Legacy persisted value only. Administrative suspension now uses SUSPENDED.
    LOCKED,
    SUSPENDED,
    DEACTIVATED,
}

public static class AccountStatusCompatibility
{
    // Keep existing string-backed rows and historical migrations readable without a data migration.
    public static AccountStatus Canonical(this AccountStatus status)
        => status == AccountStatus.LOCKED ? AccountStatus.SUSPENDED : status;
}
