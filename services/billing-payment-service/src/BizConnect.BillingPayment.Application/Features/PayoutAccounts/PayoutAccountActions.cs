using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts;
public sealed class PayoutAccountActions(IBillingActor actor)
{
    /// <summary>IAM step-up purpose required to save a receiving account.</summary>
    public const string StepUpPurpose = "payout-account";
    public Guid? ActorId => actor.Identity?.AccountId;

    public void Authorize(Guid? tenant)
    {
        if (tenant is { } id) { actor.Association(id); return; }
        var user = actor.Identity;
        BillingActor.Require(user is not null, 401, "UNAUTHENTICATED");
        BillingActor.Require(user!.RoleKind == "SYSTEM" && user.RoleCode == "SUPER_ADMIN" && user.ScopeType == "PLATFORM" && user.ScopeId is null, 403, "MERCHANT_ADMINISTRATION_FORBIDDEN");
    }

    public static PayoutAccountView View(PayoutAccount? account) => new(account?.PayoutAccountId, account?.MerchantId, account?.CredentialCiphertext.Length > 0, account?.Status, account?.Version, account?.UpdatedAt)
    {
        TenantId = account?.TenantId,
        ReviewStatus = account?.ReviewStatus,
        BankBin = account?.BankBin,
        BankName = account?.BankName,
        AccountNumber = account?.AccountNumber,
        AccountHolder = account?.AccountHolder,
        ProviderBankBin = account?.ProviderBankBin,
        ProviderAccountNumber = account?.ProviderAccountNumber,
        ProviderAccountName = account?.ProviderAccountName,
        ProviderCheckedAt = account?.ProviderCheckedAt,
        HolderMatches = account?.AccountHolder is { } holder && account.ProviderAccountName is { } reported ? PayoutBankRules.SameName(holder, reported) : null,
        BankMatches = account?.BankBin is { } bin && account.ProviderBankBin is { } reportedBin ? bin == reportedBin : null,
        NumberMatches = account?.AccountNumber is { } number && account.ProviderAccountNumber is { } reportedNumber ? number == reportedNumber : null,
        SubmittedBy = account?.SubmittedBy,
        SubmittedAt = account?.SubmittedAt,
        ReviewedBy = account?.ReviewedBy,
        ReviewedAt = account?.ReviewedAt,
        ReviewNote = account?.ReviewNote,
        LockedAt = account?.LockedAt,
        LockedBy = account?.LockedBy,
        CreatedAt = account?.CreatedAt,
    };

    /// <summary>The approved account (receiving or stopped) and the newest request still open or refused.</summary>
    public static PayoutSetupView Setup(IReadOnlyList<PayoutAccount> newestFirst, string? webhook = null)
    {
        var latest = newestFirst.FirstOrDefault();
        var current = newestFirst.FirstOrDefault(a => a.Status == ActiveStatus.ACTIVE)
            ?? newestFirst.FirstOrDefault(a => a.ReviewStatus == PayoutReviewStatus.APPROVED && a.CredentialCiphertext.Length > 0);
        var request = latest is { ReviewStatus: PayoutReviewStatus.PENDING or PayoutReviewStatus.REJECTED } ? latest : null;
        return new(current is null ? null : View(current), request is null ? null : View(request), latest?.Version, webhook);
    }
}

/// <summary>Bank details of a receiving account, checked against what PayOS reports for the merchant keys.</summary>
public static class PayoutBankRules
{
    public static string Bin(string value)
    {
        var bin = value.Trim();
        BillingActor.Require(Regex.IsMatch(bin, "^[0-9]{6,8}$", RegexOptions.CultureInvariant), 400, "INVALID_BANK_BIN");
        return bin;
    }

    public static string Number(string value)
    {
        var number = Regex.Replace(value, @"[\s.\-]", "").ToUpperInvariant();
        BillingActor.Require(Regex.IsMatch(number, "^[0-9A-Z]{4,40}$", RegexOptions.CultureInvariant), 400, "INVALID_BANK_ACCOUNT_NUMBER");
        return number;
    }

    public static string Text(string value, string code, int max = 200)
    {
        var text = Regex.Replace(value.Trim(), @"\s+", " ");
        BillingActor.Require(text.Length is >= 2 && text.Length <= max && !text.Any(char.IsControl), 400, code);
        return text;
    }

    /// <summary>Bank holder names come back upper case without accents; compare them the same way.</summary>
    public static bool SameName(string a, string b) => Fold(a) == Fold(b);

    private static string Fold(string value)
    {
        var plain = new StringBuilder();
        foreach (var c in value.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                plain.Append(char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : ' ');
        return Regex.Replace(plain.ToString(), @"\s+", " ").Trim();
    }

    /// <summary>The account PayOS pays out to must be the declared one: same bank and number.</summary>
    /// <summary>The account number PayOS reports, kept as given (it may be a VietQR Pro intermediary account).</summary>
    public static string Reported(string value)
    {
        var number = Regex.Replace(value, @"\s", "").ToUpperInvariant();
        return number.Length <= 40 ? number : number[..40];
    }

    /// <remarks>
    /// Same account when PayOS reports the approved number, or (intermediary accounts may differ per order) the same bank
    /// and holder. A different bank and holder means the merchant now pays someone else.
    /// </remarks>
    public static bool Same(PayoutAccount approved, PayOsBankAccount reported) =>
        approved.ProviderAccountNumber is not { } number || Reported(reported.AccountNumber) == number
        || (approved.ProviderBankBin is null || approved.ProviderBankBin == reported.Bin.Trim())
           && approved.ProviderAccountName is { } holder && SameName(holder, reported.AccountName);
}
