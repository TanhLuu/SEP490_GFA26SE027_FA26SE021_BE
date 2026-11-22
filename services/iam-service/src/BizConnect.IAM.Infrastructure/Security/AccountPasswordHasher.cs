using BizConnect.IAM.Application.Abstractions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace BizConnect.IAM.Infrastructure.Security;

/// <summary>Uses salted adaptive Identity PBKDF2 hashes and signals work-factor upgrades after successful verification.</summary>
/// <remarks>A fast SHA hash is suitable for random tokens, not human passwords. Password plaintext is never persisted.</remarks>
public sealed class AccountPasswordHasher(IOptions<PasswordHasherOptions> options) : IPasswordHasher
{
    private readonly PasswordHasher<object> _hasher = new(options);
    private static readonly object Subject = new();
    public string Algorithm => "ASPNETCORE_IDENTITY_PBKDF2_V3";
    public string HashPassword(string password) => _hasher.HashPassword(Subject, password);
    public PasswordVerification Verify(string storedHash, string providedPassword)
    {
        try
        {
            return _hasher.VerifyHashedPassword(Subject, storedHash, providedPassword) switch
            {
                PasswordVerificationResult.Success => PasswordVerification.Success,
                PasswordVerificationResult.SuccessRehashNeeded => PasswordVerification.SuccessRehashNeeded,
                _ => PasswordVerification.Failed
            };
        }
        catch (FormatException) { return PasswordVerification.Failed; }
    }
}
