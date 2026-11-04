using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmMfaEnrollment;
using BizConnect.IAM.Application.Features.Mfa.Commands.SetupMfaEnrollment;
using BizConnect.IAM.Application.Features.Mfa.Queries.GetMfaStatus;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using static BizConnect.IAM.UnitTests.Common.AuthFlow;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands;

// FN-004-01 Set up and confirm MFA
public sealed class SetupMfaTests
{
    private readonly MfaFlow _f = new();

    [Fact, UnitCase("FN-004-01", "UTCID01", "N", Pre = "Signed-in account without MFA", Input = "current password Password1!", Return = "PENDING authenticator; otpauth link returned")]
    public async Task FN004_01_UTCID01_SetupStartsPendingFactor()
    {
        var setup = await _f.Setup();

        Assert.StartsWith("otpauth://totp/", setup.OtpauthUri);
        Assert.Equal(MfaFactorStatus.PENDING, Assert.Single(_f.H.Mfa.Factors).Status);
    }

    [Fact, UnitCase("FN-004-01", "UTCID02", "N", Pre = "PENDING authenticator", Input = "code 123456", Return = "Authenticator ACTIVE; 8 recovery codes; must sign in again",
        Log = "MfaEnabled")]
    public async Task FN004_01_UTCID02_ConfirmActivatesFactor()
    {
        var setup = await _f.Setup();

        var result = await _f.Confirm(setup.FactorId, "123456");

        Assert.Equal(8, result.RecoveryCodes.Count);
        Assert.True(result.RequiresReauthentication);
        Assert.Equal(MfaFactorStatus.ACTIVE, _f.H.Mfa.Factors.Single().Status);
    }

    [Fact, UnitCase("FN-004-01", "UTCID03", "A", Pre = "PENDING authenticator", Input = "wrong code 000000", Return = "Stays PENDING; failure recorded", Exception = "IamException MFA_INVALID_CODE")]
    public async Task FN004_01_UTCID03_WrongCodeIsRejected()
    {
        var setup = await _f.Setup();

        await Expect.Failure(() => _f.Confirm(setup.FactorId, "000000"), "MFA_INVALID_CODE");
        Assert.Equal(FixedClock.T0, _f.H.Accounts.States[_f.Id].LastMfaFailureAt);
        Assert.Equal(MfaFactorStatus.PENDING, _f.H.Mfa.Factors.Single().Status);
    }

    [Fact, UnitCase("FN-004-01", "UTCID04", "B", Pre = "Setup started 15 minutes ago (valid 15 min)", Input = "code 123456", Return = "Not activated", Exception = "IamException MFA_SETUP_NOT_FOUND")]
    public async Task FN004_01_UTCID04_SetupExpiresAfter15Minutes()
    {
        var setup = await _f.Setup();
        _f.H.Clock.Now = FixedClock.T0.AddMinutes(15);
        _f.Session.IdleExpiresAt = _f.H.Clock.Now.AddMinutes(30);

        await Expect.Failure(() => _f.Confirm(setup.FactorId, "123456"), "MFA_SETUP_NOT_FOUND");
    }

    [Fact, UnitCase("FN-004-01", "UTCID05", "A", Pre = "Account already has an ACTIVE authenticator", Input = "set up again", Return = "No new authenticator", Exception = "IamException MFA_ALREADY_ENABLED")]
    public Task FN004_01_UTCID05_OnlyOneAuthenticator()
    {
        _f.ActiveFactor();
        return Expect.Failure(() => _f.Setup(), "MFA_ALREADY_ENABLED");
    }

    [Fact, UnitCase("FN-004-01", "UTCID06", "N", Pre = "ACTIVE authenticator; sign-in stopped at the MFA step", Input = "code 123456", Return = "Tokens issued; session MFA-verified")]
    public async Task FN004_01_UTCID06_CodeCompletesSignIn()
    {
        _f.ActiveFactor();
        _f.ChallengeIssued();

        var pair = await _f.VerifyLogin("123456");

        Assert.EndsWith("-otp", pair.AccessToken);
        Assert.Equal(FixedClock.T0, _f.Session.MfaVerifiedAt);
    }

    [Fact, UnitCase("FN-004-01", "UTCID07", "A", Pre = "Code 123456 already accepted at T0", Input = "same code again", Return = "Refused", Exception = "IamException MFA_CODE_REPLAYED")]
    public async Task FN004_01_UTCID07_CodeCannotBeReplayed()
    {
        _f.ActiveFactor();
        await _f.Reverify("123456");

        await Expect.Failure(() => _f.Reverify("123456"), "MFA_CODE_REPLAYED");
    }

    [Fact, UnitCase("FN-004-01", "UTCID08", "N", Pre = "Administrator without MFA; policy requires it", Input = "sign in, then set up and confirm with code 123456 from the enrolment step",
        Return = "Sign-in returns MFA_ENROLL; authenticator becomes ACTIVE")]
    public async Task FN004_01_UTCID08_RequiredMfaIsEnrolledAtSignIn()
    {
        var h = _f.H;
        h.Requirement.Decision = new MfaDecision(MfaRequirement.EnrollmentRequired, true);
        var challenge = Assert.IsType<MfaChallengeResult>(await h.Login(Credentials()));
        Assert.Equal("MFA_ENROLL", challenge.AuthenticationStatus);

        var mfa = h.MfaActions();
        var setup = await new SetupMfaEnrollmentCommandHandler(mfa, h.Challenges).Handle(new(new MfaEnrollRequest { ChallengeToken = challenge.MfaChallengeToken }), default);
        await new ConfirmMfaEnrollmentCommandHandler(mfa, h.Mfa, h.Challenges)
            .Handle(new(new MfaEnrollConfirmRequest { ChallengeToken = challenge.MfaChallengeToken, FactorId = setup.FactorId, Code = "123456" }), default);

        Assert.Equal(MfaFactorStatus.ACTIVE, h.Mfa.Factors.Single(f => f.FactorId == setup.FactorId).Status);
    }

    [Fact, UnitCase("FN-004-01", "UTCID09", "N", Pre = "ACTIVE authenticator with 2 unused recovery codes", Input = "view my MFA status", Return = "Enabled; TOTP; 2 recovery codes left")]
    public async Task FN004_01_UTCID09_ShowsMfaStatus()
    {
        var factor = _f.ActiveFactor();
        _f.RecoveryCode(factor, "RC-0001");
        _f.RecoveryCode(factor, "RC-0002");

        var status = await new GetMfaStatusQueryHandler(_f.H.MfaActions(), _f.H.Mfa, _f.H.Requirement).Handle(new(_f.Id, _f.Session.SessionId), default);

        Assert.True(status.Enabled);
        Assert.Equal(2, status.RecoveryCodesRemaining);
    }

    [Fact, UnitCase("FN-004-01", "UTCID10", "A", Pre = "Signed-in account without MFA", Input = "wrong current password", Return = "No authenticator", Exception = "IamException CURRENT_PASSWORD_INVALID")]
    public async Task FN004_01_UTCID10_SetupNeedsPassword()
    {
        await Expect.Failure(() => _f.Setup("Wrong1!x"), "CURRENT_PASSWORD_INVALID");
        Assert.Empty(_f.H.Mfa.Factors);
    }

    [Fact, UnitCase("FN-004-01", "UTCID11", "B", Pre = "PENDING authenticator", Input = "code 654321 from the next 30-second window", Return = "Authenticator ACTIVE (clock drift allowed)")]
    public async Task FN004_01_UTCID11_NextWindowCodeIsAccepted()
    {
        var setup = await _f.Setup();

        await _f.Confirm(setup.FactorId, "654321");

        Assert.Equal(MfaFactorStatus.ACTIVE, _f.H.Mfa.Factors.Single().Status);
    }
}
