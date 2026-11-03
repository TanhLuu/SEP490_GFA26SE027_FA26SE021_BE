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
