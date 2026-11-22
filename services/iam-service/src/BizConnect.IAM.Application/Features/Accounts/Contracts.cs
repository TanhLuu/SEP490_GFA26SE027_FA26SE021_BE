namespace BizConnect.IAM.Application.Features.Accounts;

// Secret-bearing requests intentionally do not use record-generated ToString.
public sealed class RegisterRequest
{
    public string Email { get; init; } = "";
    public string Password { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string? Phone { get; init; }
}
public sealed class VerifyEmailRequest
{
    public string Email { get; init; } = "";
    /// <summary>The 6-digit code from the verification email.</summary>
    public string Code { get; init; } = "";
}
public sealed class EmailRequest { public string Email { get; init; } = ""; }
public sealed class ResetPasswordRequest
{
    public string Email { get; init; } = "";
    /// <summary>The 6-digit code from the password reset email.</summary>
    public string Code { get; init; } = "";
    public string NewPassword { get; init; } = "";
}
public sealed class ChangePasswordRequest
{
    public string CurrentPassword { get; init; } = "";
    public string NewPassword { get; init; } = "";
}
public sealed class UpdateProfileRequest
{
    public string DisplayName { get; init; } = "";
    public string? Phone { get; init; }
}
public sealed record RegisteredAccount(Guid AccountId, string Email, string DisplayName, string Status,
    string OnboardingRole = "BUSINESS_OWNER");
public sealed record AccountProfile(Guid AccountId, string Email, string DisplayName, string? Phone,
    string Status, DateTimeOffset? EmailVerifiedAt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    string? OnboardingRole = null);

