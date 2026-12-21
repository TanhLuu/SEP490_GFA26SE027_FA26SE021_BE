using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.SetupTotp;

/// <summary>
/// Setup requires the password and must not create a second active authenticator.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SetupTotpCommandHandlerTests
{
    private readonly MfaFlow _f = new();

    [Trait("Type", "A")]
    [Fact]
    public Task OnlyOneAuthenticator()
    {
        _f.ActiveFactor();
        return Expect.Failure(() => _f.Setup(), "MFA_ALREADY_ENABLED");
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task SetupNeedsPassword()
    {
        await Expect.Failure(() => _f.Setup("Wrong1!x"), "CURRENT_PASSWORD_INVALID");
        Assert.Empty(_f.H.Mfa.Factors);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ValidPasswordCreatesPendingAuthenticator()
    {
        var setup = await _f.Setup();
        Assert.StartsWith("otpauth://totp/", setup.OtpauthUri);
    }
}
