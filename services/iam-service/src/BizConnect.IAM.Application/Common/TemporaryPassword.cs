using System.Security.Cryptography;

namespace BizConnect.IAM.Application.Common;

/// <summary>One-time password for an account created on someone's behalf. It satisfies the configured policy, exists
/// only in the creating request and its post-commit email, and the credential is flagged so it must be replaced at
/// first sign-in.</summary>
public static class TemporaryPassword
{
    // Letters and digits that are not easily confused when read from an email (no 0/O, 1/l/I).
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    /// <summary>16 characters: one of each required class, then 12 random characters (about 70 bits).</summary>
    public static string Generate(PasswordPolicy policy)
    {
        var password = "Aa1!" + RandomNumberGenerator.GetString(Alphabet, 12);
        policy.Validate(password);
        return password;
    }
}
