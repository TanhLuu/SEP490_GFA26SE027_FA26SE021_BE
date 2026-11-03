using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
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

    private static byte[] Associated(MerchantCredential c, string version) => Encoding.UTF8.GetBytes($"Billing.Merchant|{c.MerchantCredentialId:D}|{c.ScopeType}|{c.ScopeId:D}|{c.PaymentChannelId:D}|{c.ProviderCode}|{c.TenantPaymentConfigurationId:D}|{c.MerchantId}|{version}");
    public ProtectedMerchantCredential Protect(MerchantSecrets secrets, MerchantCredential binding)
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

    public MerchantSecrets Unprotect(MerchantCredential binding)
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

public sealed class MerchantCredentialSource(IMerchantStore storeMerchantStore, IMerchantCipher cipher, IConfiguration? configuration = null) : IMerchantCredentialSource
{
    public Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider provider, CancellationToken ct) => storeMerchantStore.CurrentPlatformAsync(provider, ct);
    public Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct) => storeMerchantStore.FindAsync(id, ct);
    public Task AuthorizeLegacyTenantAsync(string reference, PaymentProvider provider, Guid tenantId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // Old external references need explicit ownership; an AA cannot borrow platform/another tenant's keys.
        var entries = configuration?.GetSection("PayOSCredentials").GetChildren().Where(x => x["Reference"] == reference).Take(2).ToArray();
        BillingActor.Require(entries?.Length == 1 && Guid.TryParse(entries[0]["TenantId"], out var owner) && owner == tenantId && owner != Guid.Empty, 422, "TENANT_MERCHANT_SCOPE_NOT_CONFIGURED");
        return Task.CompletedTask;
    }

    private async Task<MerchantCredential?> Stored(string reference, PaymentProvider provider, CancellationToken ct)
    {
        if (!reference.StartsWith(MerchantReferences.Prefix, StringComparison.Ordinal))
            return null;
        var id = MerchantReferences.Parse(reference) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        var c = await storeMerchantStore.FindAsync(id, ct);
        BillingActor.Require(c is not null && c.ProviderCode == provider, 422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        return c;
    }

    public async Task<PayOsCredentials?> PayOsAsync(string reference, CancellationToken ct)
    {
        var c = await Stored(reference, PaymentProvider.PAYOS, ct);
        if (c is null)
            return null;
        var s = cipher.Unprotect(c);
        BillingActor.Require(!string.IsNullOrWhiteSpace(s.ApiKey) && !string.IsNullOrWhiteSpace(s.ChecksumKey), 422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        return new(c.MerchantId, s.ApiKey!, s.ChecksumKey!);
    }
}
