using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.Auth;

/// <summary>
/// Machine signing keys, read and parsed once per process instead of on every token. A key file is checked again at
/// most once a minute (or the configured interval) and reloaded when it changes, so a rotated key takes effect without
/// a restart. Inline PEM configuration is cached by its text and key id, so a configuration reload also takes effect.
/// A key is validated once when it is loaded: RSA, at least 2048 bits, with its private part. Keys replaced by a
/// rotation are left to the garbage collector, never disposed, because a token being signed on another thread may still
/// hold them.
/// </summary>
public static class SigningKeys
{
    private static readonly TimeSpan DefaultRecheck = TimeSpan.FromSeconds(60);
    private static readonly ConcurrentDictionary<(string Path, string KeyId), FileEntry> FileCache = new();
    private static readonly ConcurrentDictionary<(string Pem, string KeyId), RsaSecurityKey> PemCache = new();

    private sealed record FileEntry(RsaSecurityKey Key, DateTime WrittenAt, long Length, DateTimeOffset CheckedAt);

    /// <summary>The parsed key. Throws <see cref="CryptographicException"/> for a key that is not a usable RSA private
    /// key, <see cref="ArgumentException"/> for unreadable PEM and <see cref="IOException"/> when the file cannot be read.</summary>
    public static Task<RsaSecurityKey> LoadAsync(string path, string keyId, CancellationToken ct) =>
        LoadAsync(path, keyId, TimeProvider.System, DefaultRecheck, ct);

    /// <summary>Same as <see cref="LoadAsync(string, string, CancellationToken)"/> with an injectable clock and re-check interval.</summary>
    public static async Task<RsaSecurityKey> LoadAsync(string path, string keyId, TimeProvider clock, TimeSpan recheck, CancellationToken ct)
    {
        if (recheck < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(recheck));
        var name = (Path: Path.GetFullPath(path), KeyId: keyId);
        var now = clock.GetUtcNow();
        if (FileCache.TryGetValue(name, out var cached) && now - cached.CheckedAt < recheck)
            return cached.Key;
        var file = new FileInfo(name.Path);
        if (!file.Exists)
            throw new FileNotFoundException("The machine signing key file does not exist.");
        if (cached is not null && cached.WrittenAt == file.LastWriteTimeUtc && cached.Length == file.Length)
        {
            FileCache[name] = cached with { CheckedAt = now };
            return cached.Key;
        }

        var pem = await File.ReadAllTextAsync(name.Path, ct);
        var key = Parse(pem, keyId);
        FileCache[name] = new FileEntry(key, file.LastWriteTimeUtc, file.Length, now);
        return key;
    }

    /// <summary>Parses an inline PEM private key from configuration and caches it by PEM text and key id.
    /// Throws <see cref="CryptographicException"/> for a key that is not a usable RSA private key and
    /// <see cref="ArgumentException"/> for unreadable PEM.</summary>
    public static RsaSecurityKey FromPem(string pem, string keyId)
    {
        var name = (Pem: pem, KeyId: keyId);
        if (PemCache.TryGetValue(name, out var cached))
            return cached;
        var key = Parse(pem, keyId);
        // Configuration rotates rarely; a flood of distinct values must not grow the cache without bound.
        if (PemCache.Count >= 64)
            PemCache.Clear();
        return PemCache.GetOrAdd(name, key);
    }

    /// <summary>Signing credentials for one token over the cached key.</summary>
    public static SigningCredentials Credentials(RsaSecurityKey key) =>
        new(new RsaSecurityKey(key.Rsa) { KeyId = key.KeyId, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256);

    private static RsaSecurityKey Parse(string pem, string keyId)
    {
        if (!pem.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.Ordinal) && !pem.StartsWith("-----BEGIN RSA PRIVATE KEY-----", StringComparison.Ordinal))
            throw new CryptographicException("The machine signing key is not a private key.");
        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048)
                throw new CryptographicException("The machine signing key is too small.");
            var parameters = rsa.ExportParameters(true);
            var hasPrivate = parameters.D is { Length: > 0 };
            foreach (var part in new[] { parameters.D, parameters.P, parameters.Q, parameters.DP, parameters.DQ, parameters.InverseQ })
                if (part is not null)
                    CryptographicOperations.ZeroMemory(part);
            if (!hasPrivate)
                throw new CryptographicException("The machine signing key has no private part.");
            return new RsaSecurityKey(rsa) { KeyId = keyId };
        }
        catch
        {
            rsa.Dispose();
            throw;
        }
    }
}
