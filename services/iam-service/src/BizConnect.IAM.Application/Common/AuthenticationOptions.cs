using BizConnect.IAM.Domain.Entities;

namespace BizConnect.IAM.Application.Common;

/// <summary>Failed-attempt threshold and bounded temporary lockout, independent of the administrative account status.</summary>
public sealed class LoginSecurityOptions
{
    public int MaxFailedAttempts { get; set; } = 5;
    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);
}
/// <summary>Idle/absolute expiry and throttled activity writes; refresh cannot extend the absolute session lifetime.</summary>
public sealed class SessionOptions
{
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromMinutes(30);
    public TimeSpan AbsoluteLifetime { get; set; } = TimeSpan.FromDays(7);
    public TimeSpan ActivityUpdateInterval { get; set; } = TimeSpan.FromMinutes(5);
}
/// <summary>Upper bound on a refresh secret's lifetime, additionally capped by its owning session.</summary>
public sealed class RefreshTokenOptions
{
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromDays(7);
}
/// <summary>Mutates failure evidence only while the caller holds the shared account security lock.</summary>
/// <remarks>A plain read/increment/write without that lock loses concurrent failures and weakens lockout enforcement.</remarks>
public sealed class LoginSecurityPolicy(LoginSecurityOptions options)
{
    public bool IsLocked(AccountSecurityState state, DateTimeOffset now) => state.LockedUntil > now;
    public bool Fail(AccountSecurityState state, DateTimeOffset now)
    {
        if (state.LockedUntil <= now) { state.FailedLoginCount = 0; state.LockedUntil = null; }
        state.FailedLoginCount = Math.Min(state.FailedLoginCount, int.MaxValue - 1) + 1;
        state.LastFailedLoginAt = state.UpdatedAt = now;
        if (state.FailedLoginCount < options.MaxFailedAttempts || IsLocked(state, now)) return false;
        state.LockedUntil = now + options.LockoutDuration;
        return true;
    }
    public void Succeed(AccountSecurityState state, DateTimeOffset now)
    {
        state.FailedLoginCount = 0;
        state.LockedUntil = null;
        state.LastSuccessfulLoginAt = state.UpdatedAt = now;
    }
}
