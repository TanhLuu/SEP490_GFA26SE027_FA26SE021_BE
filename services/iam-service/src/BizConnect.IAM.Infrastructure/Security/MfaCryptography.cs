using System.Security.Cryptography;
using System.Text;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Mfa;
using OtpNet;

namespace BizConnect.IAM.Infrastructure.Security;

/// <summary>Versioned AES-256 key ring supplied by secret configuration outside source control and database storage.</summary>
public sealed class MfaEncryptionOptions
{
    public string ActiveKeyVersion { get; set; } = "";
    public Dictionary<string, string> Keys { get; set; } = new();
    public bool IsValid()
    {
        if (string.IsNullOrWhiteSpace(ActiveKeyVersion) || !Keys.ContainsKey(ActiveKeyVersion)) return false;
        foreach (var item in Keys)
        {
            if (string.IsNullOrWhiteSpace(item.Key) || item.Key.Length > 50) return false;
            try { var bytes = Convert.FromBase64String(item.Value); var valid = bytes.Length == 32; CryptographicOperations.ZeroMemory(bytes); if (!valid) return false; }
            catch (FormatException) { return false; }
        }
        return true;
    }
}
/// <summary>Protects recoverable TOTP seeds with AES-GCM, random nonces and account/factor-bound authenticated data.</summary>
/// <remarks>Key versions allow old ciphertext to decrypt during rotation. AAD prevents copying a seed between accounts.
/// Authentication tags reject tampering; decryption failures never fall back to plaintext or another key.</remarks>
public sealed class AesMfaSecretProtector : IMfaSecretProtector, IDisposable
{
    private readonly string _active;
    private readonly Dictionary<string, byte[]> _keys;
    public AesMfaSecretProtector(MfaEncryptionOptions options)
    {
        if (!options.IsValid()) throw new InvalidOperationException("MFA encryption configuration is invalid.");
        _active = options.ActiveKeyVersion;
        _keys = options.Keys.ToDictionary(x => x.Key, x => Convert.FromBase64String(x.Value));
    }
    private static byte[] Aad(Guid factor, Guid account) => Encoding.UTF8.GetBytes($"BizConnect:IAM:MFA:{factor:D}:{account:D}");
    public ProtectedMfaSecret Encrypt(Guid factorId, Guid accountId, byte[] secret)
    {
        // v1: [version:1][nonce:12][tag:16][ciphertext:remaining].
        var envelope = new byte[29 + secret.Length];
        envelope[0] = 1;
        RandomNumberGenerator.Fill(envelope.AsSpan(1, 12));
        using var aes = new AesGcm(_keys[_active], 16);
        aes.Encrypt(envelope.AsSpan(1, 12), secret, envelope.AsSpan(29), envelope.AsSpan(13, 16), Aad(factorId, accountId));
        return new(envelope, _active);
    }
    public byte[] Decrypt(Guid factorId, Guid accountId, byte[] ciphertext, string keyVersion)
    {
        if (ciphertext.Length < 49 || ciphertext[0] != 1 || !_keys.TryGetValue(keyVersion, out var key))
            throw new CryptographicException("MFA secret could not be decrypted.");
        var plaintext = new byte[ciphertext.Length - 29];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(ciphertext.AsSpan(1, 12), ciphertext.AsSpan(29), ciphertext.AsSpan(13, 16), plaintext, Aad(factorId, accountId));
            return plaintext;
        }
        catch { CryptographicOperations.ZeroMemory(plaintext); throw; }
    }
    public void Dispose() { foreach (var key in _keys.Values) CryptographicOperations.ZeroMemory(key); }
}
/// <summary>Uses six-digit, 30-second TOTP with a bounded skew window; the store rejects reuse of accepted time steps.</summary>
public sealed class TotpService(TotpOptions options) : ITotpService
{
    public byte[] GenerateSecret() => RandomNumberGenerator.GetBytes(20);
    public MfaSetupResult Setup(Guid factorId, string email, byte[] secret)
    {
        var manual = Base32Encoding.ToString(secret);
        var uri = $"otpauth://totp/{Uri.EscapeDataString(options.Issuer)}:{Uri.EscapeDataString(email)}?secret={manual}&issuer={Uri.EscapeDataString(options.Issuer)}&algorithm=SHA1&digits={options.Digits}&period={options.PeriodSeconds}";
        return new() { FactorId = factorId, ManualKey = manual, OtpauthUri = uri, Issuer = options.Issuer,
            AccountName = email, Digits = options.Digits, Period = options.PeriodSeconds };
    }
    public DateTimeOffset? Verify(byte[] secret, string code, DateTimeOffset now)
    {
        if (code is null || code.Length != options.Digits || code.Any(x => x < '0' || x > '9')) return null;
        var totp = new Totp(secret, options.PeriodSeconds, OtpHashMode.Sha1, options.Digits);
        return totp.VerifyTotp(now.UtcDateTime, code, out var step, new VerificationWindow(options.AllowedPastWindows, options.AllowedFutureWindows))
            ? DateTimeOffset.FromUnixTimeSeconds(checked(step * options.PeriodSeconds)) : null;
    }
}
/// <summary>Generates high-entropy recovery codes returned once; normalization preserves entropy before hashing.</summary>
public sealed class RecoveryCodeService(TotpOptions options) : IRecoveryCodeService
{
    public IReadOnlyList<GeneratedToken> Generate() => Enumerable.Range(0, options.RecoveryCodeCount).Select(_ =>
    {
        // 128 random bits; uppercase hex, grouped for transcription, no entropy lost by normalization.
        var raw = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var formatted = string.Join('-', Enumerable.Range(0, 8).Select(i => raw.Substring(i * 4, 4)));
        return new GeneratedToken(formatted, Hash(formatted)!);
    }).ToArray();
    public byte[]? Hash(string code)
    {
        if (code is null || code.Length > 128) return null;
        var normalized = code.Trim().Replace("-", "", StringComparison.Ordinal).ToUpperInvariant();
        if (normalized.Length != 32 || normalized.Any(x => !Uri.IsHexDigit(x))) return null;
        return SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
    }
}
