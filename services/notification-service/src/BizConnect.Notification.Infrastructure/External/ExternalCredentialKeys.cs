using System.Text.RegularExpressions;
using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using Microsoft.Extensions.Configuration;

namespace BizConnect.Notification.Infrastructure.External;

public sealed class ExternalCredentialKeys(IConfiguration configuration) : ICredentialKeySource
{
    public string CurrentVersion => configuration["CredentialEncryption:CurrentKeyVersion"] is { } version &&
        Regex.IsMatch(version, "^[A-Za-z0-9_-]{1,50}$") ? version : throw Unavailable();
    public byte[] GetKey(string version)
    {
        if (!Regex.IsMatch(version, "^[A-Za-z0-9_-]{1,50}$")) throw Unavailable();
        var value = configuration[$"CredentialEncryption:Keys:{version}"];
        if (value is null) throw Unavailable();
        byte[] key;
        try { key = Convert.FromBase64String(value); }
        catch (FormatException) { throw Unavailable(); }
        if (key.Length == 32) return key;
        System.Security.Cryptography.CryptographicOperations.ZeroMemory(key);
        throw Unavailable();
    }
    private static AdminFault Unavailable() => new(503, "CREDENTIAL_ENCRYPTION_UNAVAILABLE");
}
