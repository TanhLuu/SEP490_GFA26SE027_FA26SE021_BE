using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmMfaEnrollment;
using BizConnect.IAM.Application.Features.Mfa.Commands.SetupMfaEnrollment;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;
using static BizConnect.IAM.UnitTests.Common.AuthFlow;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.ConfirmMfaEnrollment;

/// <summary>
/// Confirm required enrolment during sign-in using the pending authenticator.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ConfirmMfaEnrollmentCommandHandlerTests
{
    private readonly MfaFlow _f = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task RequiredMfaIsEnrolledAtSignIn()
    {
        var h = _f.H;
        h.Requirement.Decision = new MfaDecision(MfaRequirement.EnrollmentRequired, true);
        var challenge = Assert.IsType<MfaChallengeResult>(await h.Login(Credentials()));
        Assert.Equal("MFA_ENROLL", challenge.AuthenticationStatus);

        var identity = h.Challenges.Identity!;
        var mfa = h.MfaActions();
        var setup = await new SetupMfaEnrollmentCommandHandler(mfa, h.Challenges).Handle(new(new MfaEnrollRequest { ChallengeToken = challenge.MfaChallengeToken }), default);
        await new ConfirmMfaEnrollmentCommandHandler(mfa, h.Mfa, h.Challenges)
            .Handle(new(new MfaEnrollConfirmRequest { ChallengeToken = challenge.MfaChallengeToken, FactorId = setup.FactorId, Code = "123456" }), default);

        Assert.Equal((identity.AccountId, identity.SessionId), Assert.Single(h.Mfa.OtherSessionRevocations));
        Assert.Equal(MfaFactorStatus.ACTIVE, h.Mfa.Factors.Single(f => f.FactorId == setup.FactorId).Status);
    }
}
