using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.RegenerateRecoveryCodes;

/// <summary>
/// Replacing recovery codes must invalidate the previous set.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RegenerateRecoveryCodesCommandHandlerTests
{


    [Trait("Type", "N")]
    [Fact]
    public async Task RegenerateReplacesCodes()
    {
        var f = new MfaFlow(recentMfa: true);
        f.RecoveryCode(f.ActiveFactor(), "OLD-0001");

        var result = await f.Regenerate();

        Assert.Equal(8, result.RecoveryCodes.Count);
        Assert.Equal(FixedClock.T0, f.H.Mfa.Codes[0].ExpiresAt);
    }
}
