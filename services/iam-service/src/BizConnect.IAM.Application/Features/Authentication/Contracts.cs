namespace BizConnect.IAM.Application.Features.Authentication;

public sealed class LoginRequest
{
    public string Email { get; init; } = "";
    public string Password { get; init; } = "";
    public LoginDevice? Device { get; init; }
    /// <summary>"BUSINESS_MOBILE" from the Business app: administration accounts are refused there after the
    /// password check, before any MFA step or session (they sign in on the Web).</summary>
    public string? Channel { get; init; }
}
public sealed class LoginDevice
{
    public string? Identifier { get; init; }
    public string? Name { get; init; }
    public string? Platform { get; init; }
    public string? Browser { get; init; }
}
public sealed class RefreshRequest { public string RefreshToken { get; init; } = ""; }
// Secret-bearing objects intentionally do not generate a record ToString().
public abstract class LoginResult;
public sealed class MfaChallengeResult : LoginResult
{
    public required string AuthenticationStatus { get; init; }
    public required string MfaChallengeToken { get; init; }
    public DateTimeOffset ChallengeExpiresAt { get; init; }
    public required IReadOnlyList<string> AvailableMethods { get; init; }
}
public sealed class TokenPair : LoginResult
{
    public required string AccessToken { get; init; }
    public required string RefreshToken { get; init; }
    public string TokenType => "Bearer";
    public DateTimeOffset AccessTokenExpiresAt { get; init; }
    public DateTimeOffset RefreshTokenExpiresAt { get; init; }
    public Guid SessionId { get; init; }
}
public sealed class AccessTokenResult
{
    public required string Token { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}
public sealed record SessionView(Guid SessionId, Guid? DeviceId, string? DeviceName, string? Platform,
    string? Browser, string? IpAddress, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt,
    DateTimeOffset IdleExpiresAt, DateTimeOffset AbsoluteExpiresAt, bool MfaVerified,
    DateTimeOffset? RevokedAt, bool IsCurrent);
public sealed record DeviceView(Guid DeviceId, string? DeviceName, string? Platform, string? Browser,
    DateTimeOffset FirstSeenAt, DateTimeOffset LastSeenAt, DateTimeOffset? RevokedAt);

public sealed class InitialPasswordRequest
{
    public string ChallengeToken { get; init; } = "";
    public string NewPassword { get; init; } = "";
}
