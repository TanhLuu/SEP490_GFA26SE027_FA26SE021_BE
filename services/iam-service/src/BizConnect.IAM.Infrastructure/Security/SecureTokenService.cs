using System.Security.Cryptography;
using System.Text;
using BizConnect.IAM.Application.Abstractions;
using Microsoft.AspNetCore.WebUtilities;

namespace BizConnect.IAM.Infrastructure.Security;

/// <summary>Generates 256-bit random bearer tokens; SHA-256 hashes allow lookup without storing usable secrets.</summary>
public sealed class SecureTokenService : ISecureTokenService
{
    public GeneratedToken Generate()
    {
        var raw = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        return new GeneratedToken(raw, Hash(raw));
    }
    public byte[] Hash(string rawToken) => SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
}
