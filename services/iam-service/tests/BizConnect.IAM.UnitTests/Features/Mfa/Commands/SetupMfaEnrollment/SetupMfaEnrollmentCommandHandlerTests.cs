using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Features.Mfa.Commands.SetupMfaEnrollment;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;
using static BizConnect.IAM.UnitTests.Common.AuthFlow;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.SetupMfaEnrollment;

public sealed class SetupMfaEnrollmentCommandHandlerTests
{
    private readonly IamHarness _h = new();

    private Task<MfaSetupResult> Setup(string challengeToken) =>
        new SetupMfaEnrollmentCommandHandler(_h.MfaActions(), _h.Challenges).Handle(new(new MfaEnrollRequest { ChallengeToken = challengeToken }), default);

    [Fact]
    public async Task RequiredEnrollmentStartsPendingAuthenticator()
    {
        _h.Accounts.Seed();
        _h.Requirement.Decision = new MfaDecision(MfaRequirement.EnrollmentRequired, true);
        var challenge = Assert.IsType<MfaChallengeResult>(await _h.Login(Credentials()));

        var setup = await Setup(challenge.MfaChallengeToken);

        Assert.Equal(MfaFactorStatus.PENDING, _h.Mfa.Factors.Single(f => f.FactorId == setup.FactorId).Status);
        Assert.StartsWith("otpauth://totp/", setup.OtpauthUri);
    }

    [Fact]
    public async Task VerificationChallengeCannotStartEnrollment()
    {
        _h.Accounts.Seed();
        _h.Requirement.Decision = new MfaDecision(MfaRequirement.EnrollmentRequired, true);
        await _h.Login(Credentials());

        await Expect.Failure(() => Setup("challenge:MFA_VERIFY"), "MFA_CHALLENGE_INVALID");
        Assert.Empty(_h.Mfa.Factors);
    }
}
