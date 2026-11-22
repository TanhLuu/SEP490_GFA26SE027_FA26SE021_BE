namespace BizConnect.PlatformTenant.Application.Features.SupportNotifications;

/// <summary>
/// Billing reports that an association receiving account was submitted (Super Admins review it) or decided (the
/// association's admins are told). Only the bank and the last four digits of the account travel.
/// </summary>
public static class PayoutAccountNotice
{
    public const string BillingEventType = "billing.payout_account.review_changed.v1";
    public const string EventType = "platform.payout_account.notice.v1";
    public const string ObjectType = "PAYOUT_ACCOUNT";

    public sealed record Fact(Guid TenantId, Guid PayoutAccountId, string Action, string? BankName, string? AccountLast4);

    public static bool Valid(Fact fact) =>
        fact.TenantId != Guid.Empty && fact.PayoutAccountId != Guid.Empty && fact.Action is "SUBMITTED" or "APPROVED" or "REJECTED" or "LOCKED" or "UNLOCKED"
        && (fact.BankName is null || fact.BankName.Length <= 200) && (fact.AccountLast4 is null || fact.AccountLast4.Length <= 4 && fact.AccountLast4.All(char.IsAsciiLetterOrDigit));

    public static string Account(Fact fact) =>
        string.Join(" ", new[] { fact.BankName, fact.AccountLast4 is null ? null : "••••" + fact.AccountLast4 }.Where(x => !string.IsNullOrWhiteSpace(x)));
}
