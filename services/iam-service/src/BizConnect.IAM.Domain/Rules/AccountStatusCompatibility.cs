using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Rules;

public static class AccountStatusCompatibility
{
    // Keep existing string-backed rows and historical migrations readable without a data migration.
    public static AccountStatus Canonical(this AccountStatus status)
        => status == AccountStatus.LOCKED ? AccountStatus.SUSPENDED : status;
}
