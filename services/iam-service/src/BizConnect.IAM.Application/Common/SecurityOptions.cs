namespace BizConnect.IAM.Application.Common;

/// <summary>Bounded password input policy validated at startup; password text is never trimmed or normalized.</summary>
public sealed class PasswordPolicyOptions
{
    /// <summary>Longest password accepted when one is checked (sign-in, current password). Larger than the policy
    /// maximum so passwords set before a tighter policy, and temporary passwords already sent, still verify.</summary>
    public const int InputMaximumLength = 128;

    public int MinimumLength { get; set; } = 8;
    public int MaximumLength { get; set; } = 16;
    public bool RequireUppercase { get; set; } = true;
    public bool RequireLowercase { get; set; } = true;
    public bool RequireDigit { get; set; } = true;
    public bool RequireNonAlphanumeric { get; set; } = true;
}

/// <summary>Short, bounded verification/reset lifetimes and anti-abuse issuance cooldowns.</summary>
public sealed class AccountActionTokenOptions
{
    public TimeSpan EmailVerificationLifetime { get; set; } = TimeSpan.FromHours(24);
    public TimeSpan PasswordResetLifetime { get; set; } = TimeSpan.FromMinutes(30);
    public TimeSpan RequestCooldown { get; set; } = TimeSpan.FromMinutes(1);
}
