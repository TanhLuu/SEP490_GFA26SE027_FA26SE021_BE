using System.Security.Cryptography;

namespace BizConnect.IAM.Application.Common;

/// <summary>One-time password for an account created on someone's behalf. It satisfies the configured policy, exists
/// only in the creating request and its post-commit email, and the credential is flagged so it must be replaced at
/// first sign-in.</summary>
public static class TemporaryPassword
{
    public static string Generate(PasswordPolicy policy)
    {
        var password = "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        policy.Validate(password);
        return password;
    }
}
