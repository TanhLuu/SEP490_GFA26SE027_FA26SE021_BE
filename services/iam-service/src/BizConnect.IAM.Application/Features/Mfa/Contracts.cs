namespace BizConnect.IAM.Application.Features.Mfa;

/// <summary>Interoperable TOTP settings and bounded challenge/setup/reverification windows, validated at startup.</summary>
public sealed class TotpOptions
{
    public string Issuer { get; set; } = "BizConnect";
    public int Digits { get; set; } = 6;
    public int PeriodSeconds { get; set; } = 30;
    public int AllowedPastWindows { get; set; } = 1;
    public int AllowedFutureWindows { get; set; } = 1;
    public TimeSpan MfaChallengeLifetime { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan RecentMfaLifetime { get; set; } = TimeSpan.FromMinutes(10);
    public TimeSpan SetupLifetime { get; set; } = TimeSpan.FromMinutes(15);
    public int RecoveryCodeCount { get; set; } = 10;
    /// <summary>Administrators and association staff must enrol MFA. A demo environment may turn this off; MFA stays optional.</summary>
    public bool MandatoryForAdministrators { get; set; } = true;
}
public sealed class MfaPasswordRequest { public string CurrentPassword { get; init; } = ""; }
/// <summary>Re-authentication before a sensitive action in another service: the password, plus a TOTP code when MFA is on.</summary>
public sealed class StepUpRequest
{
    public string Purpose { get; init; } = "";
    public string CurrentPassword { get; init; } = "";
    public string? Code { get; init; }
    public override string ToString() => "[REDACTED]";
}
public sealed class StepUpResult
{
    public required string Token { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public override string ToString() => "[REDACTED]";
}
/// <summary>Actions that accept a step-up proof; the consuming service checks the purpose it expects.</summary>
public static class StepUpPurposes
{
    /// <summary>Billing: submitting or changing the account that receives an association's or the platform's money.</summary>
    public const string PayoutAccount = "payout-account";
    public static bool Known(string purpose) => purpose is PayoutAccount;
}
public sealed class MfaCodeRequest { public string Code { get; init; } = ""; }
public sealed class MfaConfirmRequest
{
    public Guid FactorId { get; init; }
    public string Code { get; init; } = "";
}
public sealed class MfaChallengeRequest
{
    public string ChallengeToken { get; init; } = "";
    public string Code { get; init; } = "";
}
public sealed class MfaRecoveryRequest
{
    public string ChallengeToken { get; init; } = "";
    public string RecoveryCode { get; init; } = "";
}
public sealed class MfaEnrollRequest { public string ChallengeToken { get; init; } = ""; }
public sealed class MfaEnrollConfirmRequest
{
    public string ChallengeToken { get; init; } = "";
    public Guid FactorId { get; init; }
    public string Code { get; init; } = "";
}
// These classes deliberately have no generated secret-bearing ToString.
public sealed class MfaSetupResult
{
    public Guid FactorId { get; init; }
    public required string ManualKey { get; init; }
    public required string OtpauthUri { get; init; }
    public required string Issuer { get; init; }
    public required string AccountName { get; init; }
    public int Digits { get; init; }
    public int Period { get; init; }
}
public sealed class MfaRecoveryResult
{
    public required IReadOnlyList<string> RecoveryCodes { get; init; }
    public bool RequiresReauthentication { get; init; }
}
public sealed class MfaEnrollmentResult
{
    public required Authentication.TokenPair Tokens { get; init; }
    public required IReadOnlyList<string> RecoveryCodes { get; init; }
}
public sealed record MfaStatus(bool Enabled, string? FactorType, DateTimeOffset? VerifiedAt,
    int RecoveryCodesRemaining, bool RequiredByPolicy);
public enum MfaRequirement { None, ChallengeRequired, EnrollmentRequired }
public sealed record MfaDecision(MfaRequirement Requirement, bool RequiredByPolicy);
public sealed record MfaChallengeIdentity(Guid AccountId, Guid SessionId, Guid SecurityStamp, string Purpose);
public sealed class ProtectedMfaSecret(byte[] ciphertext, string keyVersion)
{
    public byte[] Ciphertext { get; } = ciphertext;
    public string KeyVersion { get; } = keyVersion;
}
