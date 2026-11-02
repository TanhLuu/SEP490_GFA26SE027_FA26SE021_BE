using System.Security.Cryptography;
using System.Text;

namespace BizConnect.Notification.Application.Features.EmailConfigurations;

public sealed class CredentialCipher(ICredentialKeySource keys) : ICredentialCipher
{
    // SMTP authentication needs the original secret later, so a one-way IAM password hash cannot be used.
    // Authenticated ciphertext is bound to both its configuration row and external key version.
    public ProtectedCredential Protect(string plaintext, Guid configurationId)
    {
        var version = keys.CurrentVersion;
        var key = keys.GetKey(version);
        var input = Encoding.UTF8.GetBytes(plaintext);
        var envelope = new byte[29 + input.Length];
        envelope[0] = 1;
        RandomNumberGenerator.Fill(envelope.AsSpan(1, 12));
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Encrypt(envelope.AsSpan(1, 12), input, envelope.AsSpan(29), envelope.AsSpan(13, 16), Associated(configurationId, version));
            return new(envelope, version);
        }
        finally { CryptographicOperations.ZeroMemory(input); CryptographicOperations.ZeroMemory(key); }
    }
    public string Unprotect(byte[] ciphertext, string keyVersion, Guid configurationId)
    {
        if (ciphertext.Length < 30 || ciphertext[0] != 1) throw new CryptographicException("Invalid credential envelope.");
        var key = keys.GetKey(keyVersion);
        var output = new byte[ciphertext.Length - 29];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(ciphertext.AsSpan(1, 12), ciphertext.AsSpan(29), ciphertext.AsSpan(13, 16), output, Associated(configurationId, keyVersion));
            return Encoding.UTF8.GetString(output);
        }
        finally { CryptographicOperations.ZeroMemory(output); CryptographicOperations.ZeroMemory(key); }
    }
    private static byte[] Associated(Guid id, string version) => Encoding.UTF8.GetBytes($"Notification.SmtpCredential|{id:D}|{version}");
}
