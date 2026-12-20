using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.ReverifyMfa;

/// <summary>
/// Only a fresh valid code can update the MFA verification time. Replayed codes are rejected.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ReverifyMfaCommandHandlerTests
{
    private readonly MfaFlow _f = new();

    [Trait("Type", "A")]
    [Fact]
    public async Task CodeCannotBeReplayed()
    {
        _f.ActiveFactor();
        await _f.Reverify("123456");

        await Expect.Failure(() => _f.Reverify("123456"), "MFA_CODE_REPLAYED");
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ValidCodeUpdatesMfaVerifiedAt()
    {
        _f.ActiveFactor();
        await _f.Reverify("123456");
        Assert.Equal(FixedClock.T0, _f.Session.MfaVerifiedAt);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task InvalidCodeIsRejected()
    {
        _f.ActiveFactor();
        return Assert.ThrowsAnyAsync<Exception>(() => _f.Reverify("000000"));
    }
}
