using BizConnect.Tenancy;

namespace BizConnect.Notification.Infrastructure.Persistence;

/// <summary>Which associations have notified an account, so that opening an inbox reads only their schemas.</summary>
public static class AccountTenants
{
    public static readonly TenantIndex Index = new("notification_account_tenants", "account_id");
    /// <summary>The table whose rows feed the index.</summary>
    public const string Table = "notification_recipient";
}
