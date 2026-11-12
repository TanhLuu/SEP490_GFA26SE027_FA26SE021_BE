using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using System.Text.RegularExpressions;
using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
/// <summary>
/// The platform account (Super Admin) receives money at once. An association's account is only submitted: it waits for a
/// Super Admin, and the approved account keeps receiving meanwhile. Either way PayOS must confirm, for the keys entered,
/// that it pays out to the declared bank account.
/// </summary>
public sealed class SavePayoutAccountCommandHandler(PayoutAccountActions access, IPayoutAccountStore store, IMerchantCipher cipher, TimeProvider clock, IWebhookRegistrar webhooks, IPayOsAccountProbe probe, IStepUpVerifier stepUp) : IRequestHandler<SavePayoutAccountCommand, PayoutSetupView>
{
    public async Task<PayoutSetupView> Handle(SavePayoutAccountCommand request, CancellationToken ct)
    {
        access.Authorize(request.TenantId);
        var input = request.Input;
        // Where money goes is changed only by someone who just proved they are the account owner, not by a stolen session.
        BillingActor.Require(await stepUp.VerifyAsync(input.StepUpToken, access.ActorId ?? Guid.Empty, PayoutAccountActions.StepUpPurpose, ct), 403, "STEP_UP_REQUIRED");
        var merchant = input.MerchantId.Trim();
        BillingActor.Require(Regex.IsMatch(merchant, "^[A-Za-z0-9_-]{1,100}$", RegexOptions.CultureInvariant), 400, "INVALID_MERCHANT_ID");
        var bin = PayoutBankRules.Bin(input.BankBin);
        var bankName = PayoutBankRules.Text(input.BankName, "INVALID_BANK_NAME");
        var number = PayoutBankRules.Number(input.AccountNumber);
        var holder = PayoutBankRules.Text(input.AccountHolder, "INVALID_ACCOUNT_HOLDER");

        // Keys left blank reuse the stored keys of the same merchant (newest request first, then the approved account).
        var latest = await store.LatestAsync(request.TenantId, ct);
        BillingActor.Require(latest?.Version == input.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
        var reuse = string.IsNullOrEmpty(input.ApiKey) || string.IsNullOrEmpty(input.ChecksumKey);
        var stored = !reuse ? null
            : latest is { CredentialCiphertext.Length: > 0 } && latest.MerchantId == merchant ? latest
            : await store.ActiveAsync(request.TenantId, ct) is { } active && active.MerchantId == merchant ? active : null;
        var previous = stored is null ? new MerchantSecrets() : cipher.Unprotect(stored);
        MerchantSecrets keys = new() { ApiKey = Key(input.ApiKey, previous.ApiKey), ChecksumKey = Key(input.ChecksumKey, previous.ChecksumKey) };

        var reported = await probe.ProbeAsync(merchant, keys, ct);
        // VietQR Pro merchants are paid through an intermediary (virtual) account, so PayOS may report another number than
        // the real one. Both are kept; the Super Admin compares them, chiefly the holder name.

        var platform = request.TenantId is null;
        var rows = await store.InScopeTransactionAsync(request.TenantId, async () =>
        {
            var current = await store.LatestAsync(request.TenantId, ct);
            BillingActor.Require(current?.Version == input.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
            var now = clock.GetUtcNow();
            // A newer request replaces the one still waiting.
            if (current is { ReviewStatus: PayoutReviewStatus.PENDING })
            {
                current.ReviewStatus = PayoutReviewStatus.WITHDRAWN;
                current.UpdatedAt = now;
                current.Version = Guid.NewGuid();
                await store.SaveAsync(ct);
            }
            var account = new PayoutAccount
            {
                PayoutAccountId = Guid.NewGuid(), ScopeType = platform ? "PLATFORM" : "TENANT", TenantId = request.TenantId, MerchantId = merchant,
                Status = platform ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE,
                ReviewStatus = platform ? PayoutReviewStatus.APPROVED : PayoutReviewStatus.PENDING,
                BankBin = bin, BankName = bankName, AccountNumber = number, AccountHolder = holder,
                ProviderBankBin = reported.Bin.Trim(), ProviderAccountNumber = PayoutBankRules.Reported(reported.AccountNumber), ProviderAccountName = reported.AccountName.Trim(), ProviderCheckedAt = now,
                SubmittedBy = access.ActorId, SubmittedAt = now,
                ReviewedBy = platform ? access.ActorId : null, ReviewedAt = platform ? now : null,
                CreatedAt = now, UpdatedAt = now, Version = Guid.NewGuid()
            };
            var encrypted = cipher.Protect(keys, account);
            account.CredentialCiphertext = encrypted.Ciphertext;
            account.CredentialKeyVersion = encrypted.KeyVersion;
            if (platform && await store.ActiveAsync(null, ct) is { } active)
            {
                active.Status = ActiveStatus.INACTIVE;
                active.UpdatedAt = now;
                active.Version = Guid.NewGuid();
                await store.SaveAsync(ct);
            }
            store.Add(account);
            if (!platform)
                store.AddEvent(PayoutAccountEvents.Changed(account, PayoutAccountEvents.Submitted, now));
            await store.SaveAsync(ct);
            return platform ? new[] { account } : await store.ListAsync(request.TenantId, null, 50, ct);
        }, ct);
        // The association's webhook is registered when a Super Admin approves its account.
        var webhook = platform ? await webhooks.RegisterAsync(PaymentProvider.PAYOS, merchant, keys, ct) : null;
        return PayoutAccountActions.Setup(rows, webhook);
    }

    private static string Key(string? input, string? old)
    {
        var value = string.IsNullOrEmpty(input) ? old : input;
        BillingActor.Require(!string.IsNullOrWhiteSpace(value) && value.Length <= 256 && !value.Any(char.IsControl), 400, "MERCHANT_CREDENTIAL_REQUIRED");
        return value!;
    }
}
