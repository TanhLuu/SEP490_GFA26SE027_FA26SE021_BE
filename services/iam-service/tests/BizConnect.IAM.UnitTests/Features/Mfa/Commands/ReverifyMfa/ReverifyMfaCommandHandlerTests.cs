using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.ReverifyMfa;

public sealed class ReverifyMfaCommandHandlerTests
{
    private readonly MfaFlow _f = new();

    [Fact]
    public async Task CodeCannotBeReplayed()
    {
        _f.ActiveFactor();
        await _f.Reverify("123456");

        await Expect.Failure(() => _f.Reverify("123456"), "MFA_CODE_REPLAYED");
    }
}
