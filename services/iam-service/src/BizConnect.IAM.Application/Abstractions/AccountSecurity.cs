using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Abstractions;

public enum PasswordVerification { Failed, Success, SuccessRehashNeeded }

/// <summary>Adaptive one-way password hashing with upgrade detection; never reversible encryption.</summary>
public interface IPasswordHasher
{
    string Algorithm { get; }
    string HashPassword(string password);
    PasswordVerification Verify(string storedHash, string providedPassword);
}

// A class, not a record: the default ToString must never print the secret.
public sealed class GeneratedToken(string rawToken, byte[] hash)
{
    public string RawToken { get; } = rawToken;
    public byte[] Hash { get; } = hash;
    public override string ToString() => "[REDACTED]";
}

/// <summary>Generates high-entropy bearer secrets and their hash-only persistent representations.</summary>
public interface ISecureTokenService
{
    GeneratedToken Generate();
    byte[] Hash(string rawToken);
}

/// <summary>Confidential post-commit delivery port. Raw tokens must never enter logs, Inbox or Outbox payloads.</summary>
public interface IAccountActionMessageSender
{
    Task SendAsync(Guid accountId, string email, string displayName, AccountActionTokenPurpose purpose,
        string rawToken, DateTimeOffset expiresAt, CancellationToken cancellationToken);
}
