using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using System.Text.RegularExpressions;
using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
public sealed class SavePayoutAccountCommandHandler(PayoutAccountActions access, IPayoutAccountStore store, IMerchantCipher cipher, TimeProvider clock, IWebhookRegistrar webhooks) : IRequestHandler<SavePayoutAccountCommand, PayoutAccountView>
{
    public async Task<PayoutAccountView> Handle(SavePayoutAccountCommand request, CancellationToken ct)
    {
        access.Authorize(request.TenantId);
        MerchantSecrets saved = new();
        var view = await store.InScopeTransactionAsync(request.TenantId, async () =>
        {
            var input = request.Input;
            var merchant = input.MerchantId.Trim();
            BillingActor.Require(Regex.IsMatch(merchant, "^[A-Za-z0-9_-]{1,100}$", RegexOptions.CultureInvariant), 400, "INVALID_MERCHANT_ID");
            var current = await store.LatestAsync(request.TenantId, ct);
            BillingActor.Require(current?.Version == input.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
            var previous = current?.MerchantId == merchant && (string.IsNullOrEmpty(input.ApiKey) || string.IsNullOrEmpty(input.ChecksumKey)) && current.CredentialCiphertext.Length > 0 ? cipher.Unprotect(current) : new MerchantSecrets();
            saved = new() { ApiKey = Key(input.ApiKey, previous.ApiKey), ChecksumKey = Key(input.ChecksumKey, previous.ChecksumKey) };
            var now = clock.GetUtcNow();
            var account = new PayoutAccount { PayoutAccountId = Guid.NewGuid(), ScopeType = request.TenantId is null ? "PLATFORM" : "TENANT", TenantId = request.TenantId, MerchantId = merchant, Status = ActiveStatus.ACTIVE, CreatedAt = now, UpdatedAt = now, Version = Guid.NewGuid() };
            var encrypted = cipher.Protect(saved, account);
            account.CredentialCiphertext = encrypted.Ciphertext;
            account.CredentialKeyVersion = encrypted.KeyVersion;
            var active = await store.ActiveAsync(request.TenantId, ct);
            if (active is not null) { active.Status = ActiveStatus.INACTIVE; active.UpdatedAt = now; active.Version = Guid.NewGuid(); await store.SaveAsync(ct); }
            store.Add(account);
            await store.SaveAsync(ct);
            return PayoutAccountActions.View(account);
        }, ct);
        return view with { WebhookStatus = await webhooks.RegisterAsync(PaymentProvider.PAYOS, view.MerchantId!, saved, ct) };
    }
    private static string Key(string? input, string? old)
    {
        var value = string.IsNullOrEmpty(input) ? old : input;
        BillingActor.Require(!string.IsNullOrWhiteSpace(value) && value.Length <= 256 && !value.Any(char.IsControl), 400, "MERCHANT_CREDENTIAL_REQUIRED");
        return value!;
    }
}
