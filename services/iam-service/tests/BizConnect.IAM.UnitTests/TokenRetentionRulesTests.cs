using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Domain.Entities;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class TokenRetentionRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly TokenRetentionOptions Options = new();

    private static RefreshToken Token(DateTimeOffset expires, DateTimeOffset? revoked = null, DateTimeOffset? consumed = null) => new()
    { RefreshTokenId = Guid.NewGuid(), SessionId = Guid.NewGuid(), TokenHash = [1], IssuedAt = expires.AddDays(-30), ExpiresAt = expires,
        RevokedAt = revoked, ConsumedAt = consumed };

    [Fact]
    public void Refresh_tokens_are_kept_until_seven_days_after_expiry_whatever_their_state()
    {
        var rule = TokenRetentionRules.DeletableRefreshToken(Now, Options).Compile();
        // Revoked or consumed but not yet expired: still needed to detect a replayed (stolen) token.
        Assert.False(rule(Token(Now.AddDays(10), revoked: Now.AddDays(-1))));
        Assert.False(rule(Token(Now.AddDays(1), consumed: Now.AddDays(-5))));
        Assert.False(rule(Token(Now.AddDays(-6))));
        Assert.True(rule(Token(Now.AddDays(-8))));
        Assert.True(rule(Token(Now.AddDays(-8), revoked: Now.AddDays(-20))));
    }

    [Fact]
    public void Sessions_are_removed_thirty_days_after_revocation_or_expiry()
    {
        var rule = TokenRetentionRules.EndedSession(Now, Options).Compile();
        Session Make(DateTimeOffset idle, DateTimeOffset absolute, DateTimeOffset? revoked = null) => new()
        { SessionId = Guid.NewGuid(), AccountId = Guid.NewGuid(), CreatedAt = Now.AddDays(-90), LastSeenAt = Now.AddDays(-40),
            IdleExpiresAt = idle, AbsoluteExpiresAt = absolute, RevokedAt = revoked };
        Assert.False(rule(Make(Now.AddDays(1), Now.AddDays(20))));
        Assert.False(rule(Make(Now.AddDays(1), Now.AddDays(20), revoked: Now.AddDays(-29))));
        Assert.True(rule(Make(Now.AddDays(1), Now.AddDays(20), revoked: Now.AddDays(-31))));
        Assert.True(rule(Make(Now.AddDays(-31), Now.AddDays(20))));
        Assert.True(rule(Make(Now.AddDays(-40), Now.AddDays(-31))));
    }

    [Fact]
    public void Action_tokens_are_removed_a_week_after_expiry_use_or_invalidation()
    {
        var rule = TokenRetentionRules.DeletableActionToken(Now, Options).Compile();
        AccountActionToken Make(DateTimeOffset expires, DateTimeOffset? consumed = null, DateTimeOffset? invalidated = null) => new()
        { TokenId = Guid.NewGuid(), AccountId = Guid.NewGuid(), TokenHash = [1], ExpiresAt = expires, ConsumedAt = consumed,
            InvalidatedAt = invalidated, CreatedAt = expires.AddHours(-1) };
        Assert.False(rule(Make(Now.AddHours(1))));
        Assert.False(rule(Make(Now.AddDays(-6))));
        Assert.True(rule(Make(Now.AddDays(-8))));
        Assert.True(rule(Make(Now.AddDays(1), consumed: Now.AddDays(-8))));
        Assert.True(rule(Make(Now.AddDays(1), invalidated: Now.AddDays(-8))));
    }

    [Theory]
    [InlineData(0, 30, 7, 500)]
    [InlineData(7, 0, 7, 500)]
    [InlineData(7, 30, 7, 0)]
    public void Invalid_settings_are_rejected_at_startup(int refreshDays, int sessionDays, int actionDays, int batch)
        => Assert.False(new TokenRetentionOptions { RefreshTokenGraceDays = refreshDays, SessionRetentionDays = sessionDays,
            ActionTokenRetentionDays = actionDays, BatchSize = batch }.IsValid());

    [Fact]
    public void Defaults_are_valid() => Assert.True(new TokenRetentionOptions().IsValid());
}
