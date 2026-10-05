using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Adaptive one-way password hash and credential version. Plaintext and reversibly encrypted passwords never belong here.</summary>
public sealed class PasswordCredential
{
    public Guid AccountId { get; set; }
    public required string PasswordHash { get; set; }
    public required string Algorithm { get; set; }
    public DateTimeOffset PasswordChangedAt { get; set; }
    public bool MustChangePassword { get; set; } = false;
    public long CredentialVersion { get; set; } = 1L;
}
