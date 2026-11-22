using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>TOTP factor with authenticated ciphertext and external key version. The reversible seed is required for OTP verification.</summary>
public sealed class MfaFactor
{
    public Guid FactorId { get; set; }
    public Guid AccountId { get; set; }
    public MfaFactorType FactorType { get; set; }
    public required byte[] SecretCiphertext { get; set; }
    public required string EncryptionKeyVersion { get; set; }
    public MfaFactorStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public DateTimeOffset? LastUsedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
