using System.Security.Cryptography;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>
/// The service's private signing key, read once and reused: an evaluation signs a token for every owner call
/// (thousands per run), and re-reading and parsing the PEM file each time was the costliest part of a call.
/// A replaced key file (rotation) is picked up on the next token; an unreadable file is never cached.
/// </summary>
public static class SigningKey
{
    private static readonly object Gate = new();
    private static (string Path, DateTime Written, long Length, RSA Key)? _loaded;

    public static RSA Get(string path)
    {
        // Stamped before reading: a file replaced while it is read is simply read again next time.
        var file = new FileInfo(path);
        var (exists, written, length) = (file.Exists, file.Exists ? file.LastWriteTimeUtc : default, file.Exists ? file.Length : -1);
        lock (Gate)
        {
            if (_loaded is { } k && exists && k.Path == path && k.Written == written && k.Length == length)
                return k.Key;
            var rsa = RSA.Create();
            try
            {
                rsa.ImportFromPem(File.ReadAllText(path));
                ReportingRules.Require(rsa.KeySize >= 2048, "SOURCE_SIGNING_NOT_CONFIGURED", InsightsFailureKind.Unavailable);
                rsa.ExportParameters(true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or CryptographicException or InsightsFailure)
            {
                rsa.Dispose();
                throw new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_SIGNING_NOT_CONFIGURED");
            }
            // The previous key is not disposed: a request may still be signing with it.
            _loaded = (path, written, length, rsa);
            return rsa;
        }
    }
}
