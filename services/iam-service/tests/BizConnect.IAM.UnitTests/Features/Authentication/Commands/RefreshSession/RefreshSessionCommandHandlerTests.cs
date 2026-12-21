using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.UnitTests.Common;
using Xunit;
using static BizConnect.IAM.UnitTests.Common.AuthFlow;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Commands.RefreshSession;

/// <summary>
/// A refresh token is single-use and must stop working when the session is revoked.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RefreshSessionCommandHandlerTests
{
    private readonly IamHarness _h = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task RefreshIssuesNewTokens()
    {
        _h.Accounts.Seed();
        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials()));

        var next = await _h.Refresh(pair.RefreshToken);

        Assert.NotEqual(pair.RefreshToken, next.RefreshToken);
        Assert.False(string.IsNullOrEmpty(next.AccessToken));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task SignedOutSessionCannotRefresh()
    {
        var account = _h.Accounts.Seed();
        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials()));
        await _h.Auth.RevokeAsync(account.AccountId, null, null, FixedClock.T0, default);

        await Expect.Failure(() => _h.Refresh(pair.RefreshToken), "INVALID_REFRESH_TOKEN");
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RefreshTokenWorksOnce()
    {
        _h.Accounts.Seed();
        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials()));
        await _h.Refresh(pair.RefreshToken);

        await Expect.Failure(() => _h.Refresh(pair.RefreshToken), "INVALID_REFRESH_TOKEN");
    }
}
