using BizConnect.IAM.Application.Features.Mfa.Queries.GetMfaStatus;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Queries.GetMfaStatus;

public sealed class GetMfaStatusQueryHandlerTests
{
    private readonly MfaFlow _f = new();

    [Fact]
    public async Task ShowsMfaStatus()
    {
        var factor = _f.ActiveFactor();
        _f.RecoveryCode(factor, "RC-0001");
        _f.RecoveryCode(factor, "RC-0002");

        var status = await new GetMfaStatusQueryHandler(_f.H.MfaActions(), _f.H.Mfa, _f.H.Requirement).Handle(new(_f.Id, _f.Session.SessionId), default);

        Assert.True(status.Enabled);
        Assert.Equal(2, status.RecoveryCodesRemaining);
    }
}
