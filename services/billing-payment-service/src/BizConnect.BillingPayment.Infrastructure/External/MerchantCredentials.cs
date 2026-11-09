using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.Extensions.Configuration;

namespace BizConnect.BillingPayment.Infrastructure.External;
public sealed class MerchantCipher(IConfiguration configuration) : IMerchantCipher
{
    private static BillingException Unavailable() => new(503, "MERCHANT_ENCRYPTION_UNAVAILABLE");
    private byte[] Key(string version)
    {
        if (!Regex.IsMatch(version, "^[A-Za-z0-9_-]{1,50}$"))
            throw Unavailable();
        var encoded = configuration[$"CredentialEncryption:Keys:{version}"] ?? throw Unavailable();
        byte[] key;
        try
        {
            key = Convert.FromBase64String(encoded);
        }
        catch (FormatException)
        {
            throw Unavailable();
        }

        if (key.Length == 32)
            return key;
        CryptographicOperations.ZeroMemory(key);
        throw Unavailable();
    }

    private static byte[] Associated(PayoutAccount c, string version) => Encoding.UTF8.GetBytes($"Billing.Payout|{c.PayoutAccountId:D}|{version}");
    public ProtectedMerchantKeys Protect(MerchantSecrets secrets, PayoutAccount binding)
    {
        var version = configuration["CredentialEncryption:CurrentKeyVersion"] ?? throw Unavailable();
        var key = Key(version);
        var input = JsonSerializer.SerializeToUtf8Bytes(secrets);
        var envelope = new byte[29 + input.Length];
        envelope[0] = 1;
        RandomNumberGenerator.Fill(envelope.AsSpan(1, 12));
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Encrypt(envelope.AsSpan(1, 12), input, envelope.AsSpan(29), envelope.AsSpan(13, 16), Associated(binding, version));
            return new(envelope, version);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(input);
        }
    }

    public MerchantSecrets Unprotect(PayoutAccount binding)
    {
        var data = binding.CredentialCiphertext;
        if (data.Length < 30 || data[0] != 1)
            throw Unavailable();
        var key = Key(binding.CredentialKeyVersion);
        var output = new byte[data.Length - 29];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(data.AsSpan(1, 12), data.AsSpan(29), data.AsSpan(13, 16), output, Associated(binding, binding.CredentialKeyVersion));
            return JsonSerializer.Deserialize<MerchantSecrets>(output) ?? throw Unavailable();
        }
        catch (Exception e)when (e is CryptographicException or JsonException)
        {
            throw Unavailable();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(output);
        }
    }
}


public sealed class PayoutAccountSource(IPayoutAccountStore store, IMerchantCipher cipher) : IPayoutAccountSource
{
    public Task<PayoutAccount?> CurrentPlatformAsync(CancellationToken ct) => store.ActiveAsync(null, ct);
    public Task<PayoutAccount?> FindAsync(Guid id, CancellationToken ct) => store.FindAsync(id, ct);
    public async Task<PayOsCredentials?> PayOsAsync(string reference, CancellationToken ct)
    {
        var id = PayoutReferences.Parse(reference) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        var account = await store.FindAsync(id, ct) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        // History-only accounts (consolidated without keys) use the keys entered again for the same merchant.
        if (account.CredentialCiphertext.Length == 0)
            account = await store.ActiveAsync(account.TenantId, ct) is { } active && active.MerchantId == account.MerchantId
                ? active : throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        var secrets = cipher.Unprotect(account);
        BillingActor.Require(!string.IsNullOrWhiteSpace(secrets.ApiKey) && !string.IsNullOrWhiteSpace(secrets.ChecksumKey), 422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        return new(account.MerchantId, secrets.ApiKey!, secrets.ChecksumKey!);
    }
}
