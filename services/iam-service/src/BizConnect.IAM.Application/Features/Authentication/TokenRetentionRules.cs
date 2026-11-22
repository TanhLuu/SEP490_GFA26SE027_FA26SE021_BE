using System.Linq.Expressions;
using BizConnect.IAM.Domain.Entities;

namespace BizConnect.IAM.Application.Features.Authentication;

/// <summary>How long dead credentials are kept before the retention worker deletes them.</summary>
public sealed class TokenRetentionOptions
{
    public bool Enabled { get; set; } = true;
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(1);
    /// <summary>Days a refresh token is kept after it EXPIRES (revoked or consumed tokens included).</summary>
    public int RefreshTokenGraceDays { get; set; } = 7;
    /// <summary>Days a session is kept after it was revoked or expired.</summary>
    public int SessionRetentionDays { get; set; } = 30;
    /// <summary>Days an e-mail action token is kept after it expired, was used or was invalidated.</summary>
    public int ActionTokenRetentionDays { get; set; } = 7;
    public int BatchSize { get; set; } = 500;
    /// <summary>Upper bound of batches per table and run, so one run never holds the database for long.</summary>
    public int MaxBatchesPerRun { get; set; } = 20;
    public bool IsValid() => Interval >= TimeSpan.FromMinutes(1) && Interval <= TimeSpan.FromDays(1)
        && RefreshTokenGraceDays is >= 1 and <= 365 && SessionRetentionDays is >= 1 and <= 365
        && ActionTokenRetentionDays is >= 1 and <= 365 && BatchSize is >= 1 and <= 10000 && MaxBatchesPerRun is >= 1 and <= 1000;
}

/// <summary>What counts as deletable. Kept apart from the database code so the rules can be tested directly.</summary>
/// <remarks>A consumed refresh token must outlive its expiry: refresh-token reuse detection recognises a replayed (stolen) token
/// only while its row exists, so tokens are never removed before they expire, whatever their state.</remarks>
public static class TokenRetentionRules
{
    public static Expression<Func<RefreshToken, bool>> DeletableRefreshToken(DateTimeOffset now, TokenRetentionOptions options)
    {
        var cutoff = now.AddDays(-options.RefreshTokenGraceDays);
        return token => token.ExpiresAt < cutoff;
    }

    /// <summary>Revoked, or past its idle or absolute expiry, for longer than the retention period.</summary>
    public static Expression<Func<Session, bool>> EndedSession(DateTimeOffset now, TokenRetentionOptions options)
    {
        var cutoff = now.AddDays(-options.SessionRetentionDays);
        return session => session.RevokedAt < cutoff || session.AbsoluteExpiresAt < cutoff || session.IdleExpiresAt < cutoff;
    }

    public static Expression<Func<AccountActionToken, bool>> DeletableActionToken(DateTimeOffset now, TokenRetentionOptions options)
    {
        var cutoff = now.AddDays(-options.ActionTokenRetentionDays);
        return token => token.ExpiresAt < cutoff || token.ConsumedAt < cutoff || token.InvalidatedAt < cutoff;
    }
}
