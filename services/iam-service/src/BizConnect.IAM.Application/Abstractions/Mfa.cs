using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Abstractions;

/// <summary>Authenticated reversible protection: TOTP verification needs the seed, unlike password verification.</summary>
public interface IMfaSecretProtector
{
    ProtectedMfaSecret Encrypt(Guid factorId, Guid accountId, byte[] secret);
    byte[] Decrypt(Guid factorId, Guid accountId, byte[] ciphertext, string keyVersion);
}
/// <summary>Creates and verifies RFC-compatible time codes; persistence separately enforces step anti-replay.</summary>
public interface ITotpService
{
    byte[] GenerateSecret();
    MfaSetupResult Setup(Guid factorId, string email, byte[] secret);
    DateTimeOffset? Verify(byte[] secret, string code, DateTimeOffset now);
}
/// <summary>Returns recovery secrets once and retains only hashes for atomic single-use verification.</summary>
public interface IRecoveryCodeService
{
    IReadOnlyList<GeneratedToken> Generate();
    byte[]? Hash(string code);
}
/// <summary>Purpose-bound signed pre-authentication challenges; these must never be accepted as access JWTs.</summary>
public interface IMfaChallengeTokens
{
    MfaChallengeResult Issue(Guid accountId, Guid sessionId, Guid stamp, string purpose, DateTimeOffset now);
    MfaChallengeIdentity Validate(string token, string purpose);
}
/// <summary>Derives MFA requirements from live canonical roles and active factors, not frontend client type.</summary>
public interface IMfaRequirementEvaluator
{
    Task<MfaDecision> EvaluateAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
}
/// <summary>Whether an account holds a live role other than BUSINESS_OWNER (platform or association administration).</summary>
public interface IAdministrationRoleReader
{
    Task<bool> HoldsAdministrationRoleAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
}
/// <summary>Conditional TOTP-step, recovery-code and pending-session consumption in the account transaction.</summary>
public interface IMfaStore
{
    Task<MfaFactor?> ActiveAsync(Guid accountId, CancellationToken ct);
    /// <summary>The holder has completed MFA at least once, even when that factor was removed since.</summary>
    Task<bool> EverEnrolledAsync(Guid accountId, CancellationToken ct);
    Task<MfaFactor?> PendingAsync(Guid accountId, Guid factorId, CancellationToken ct);
    Task RevokePendingAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
    Task<bool> AcceptStepAsync(Guid factorId, MfaFactorStatus status, DateTimeOffset step, DateTimeOffset now, CancellationToken ct);
    Task RevokeFactorAsync(Guid factorId, DateTimeOffset now, CancellationToken ct);
    Task ExpireCodesAsync(Guid factorId, DateTimeOffset now, CancellationToken ct);
    Task<bool> ConsumeRecoveryAsync(Guid factorId, byte[] hash, DateTimeOffset now, CancellationToken ct);
    Task<int> RemainingAsync(Guid factorId, DateTimeOffset now, CancellationToken ct);
    Task<bool> PromoteAsync(Guid accountId, Guid sessionId, DateTimeOffset now, DateTimeOffset idle, DateTimeOffset absolute, CancellationToken ct);
    Task RevokeOtherSessionsAsync(Guid accountId, Guid keepSessionId, DateTimeOffset now, CancellationToken ct);
    void Add(MfaFactor factor);
    void Add(MfaRecoveryCode code);
}
