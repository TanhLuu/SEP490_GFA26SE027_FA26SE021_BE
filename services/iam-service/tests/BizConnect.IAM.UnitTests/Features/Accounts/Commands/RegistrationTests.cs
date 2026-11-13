using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Accounts.Commands.RegisterAccount;
using BizConnect.IAM.Application.Features.Accounts.Commands.ResendVerification;
using BizConnect.IAM.Application.Features.Accounts.Commands.VerifyEmail;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands;

public sealed class RegistrationTests
{
    private readonly IamHarness _h = new();

    private Task<RegisteredAccount> Register(string email = "new@bizconnect.test", string password = "Password1!", string? phone = "0912345678") =>
        new RegisterAccountCommandHandler(_h.Accounts, _h.Hasher, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(new RegisterRequest { Email = email, Password = password, DisplayName = "Trần Thị B", Phone = phone }), default);

    private Task Verify(string code, string email = "new@bizconnect.test") =>
        new VerifyEmailCommandHandler(_h.Accounts, _h.AccountActions(), _h.Clock).Handle(new(new VerifyEmailRequest { Email = email, Code = code }), default);

    private Task Resend(string email) => new ResendVerificationCommandHandler(_h.AccountActions()).Handle(new(new EmailRequest { Email = email }), default);

    // FN-001-01 Account registration
    [Fact, UnitCase("FN-001-01", "UTCID01", "N", Pre = "Email not registered yet", Input = "email=new@bizconnect.test; password=Password1!; phone=0912345678",
        Return = "Account PENDING_VERIFICATION; verification code emailed", Log = "AccountRegistered")]
    public async Task FN001_01_UTCID01_RegistersPendingAccount()
    {
        var result = await Register();

        Assert.Equal("PENDING_VERIFICATION", result.Status);
        var sent = Assert.Single(_h.Sender.Sent, s => s.Purpose == AccountActionTokenPurpose.EMAIL_VERIFICATION);
        Assert.Matches("^[0-9]{6}$", sent.Token);
        Assert.Contains("AccountRegistered", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-001-01", "UTCID02", "A", Pre = "owner@bizconnect.test already registered", Input = "email=OWNER@bizconnect.test", Return = "No account created",
        Exception = "IamException EMAIL_ALREADY_REGISTERED")]
    public async Task FN001_01_UTCID02_EmailIsUniqueIgnoringCase()
    {
        _h.Accounts.Seed();

        await Expect.Failure(() => Register("OWNER@bizconnect.test"), "EMAIL_ALREADY_REGISTERED");
        Assert.Single(_h.Accounts.Accounts);
    }

    [Fact, UnitCase("FN-001-02", "UTCID02", "A", Pre = "Code already used once", Input = "same code again", Return = "Unchanged", Exception = "IamException INVALID_VERIFICATION_CODE")]
    public async Task FN001_02_UTCID02_CodeWorksOnce()
    {
        await Register();
        var token = _h.Sender.Sent[0].Token;
        await Verify(token);

        await Expect.Failure(() => Verify(token), "INVALID_VERIFICATION_CODE");
    }

    [Fact, UnitCase("FN-001-02", "UTCID03", "B", Pre = "Code issued 24 hours ago (valid 24h)", Input = "code at exactly its expiry", Return = "Still PENDING_VERIFICATION",
        Exception = "IamException INVALID_VERIFICATION_CODE")]
    public async Task FN001_02_UTCID03_CodeExpiresAfter24Hours()
    {
        var registered = await Register();
        _h.Clock.Now = FixedClock.T0.AddHours(24);

        await Expect.Failure(() => Verify(_h.Sender.Sent[0].Token), "INVALID_VERIFICATION_CODE");
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, _h.Accounts.Accounts[registered.AccountId].Status);
    }

    [Fact, UnitCase("FN-001-02", "UTCID01", "N", Pre = "Last code issued 2 minutes ago", Input = "resend", Return = "Old code invalidated; new code sent")]
    public async Task FN001_02_UTCID01_ResendIssuesNewCode()
    {
        await Register();
        _h.Clock.Now = FixedClock.T0.AddMinutes(2);

        await Resend("new@bizconnect.test");

        Assert.Equal(2, _h.Sender.Sent.Count);
        Assert.NotNull(_h.Accounts.Tokens[0].InvalidatedAt);
    }

    [Fact, UnitCase("FN-001-02", "UTCID05", "A", Pre = "Code emailed; 4 wrong codes entered", Input = "a 5th wrong code, then the right code",
        Return = "Code stops working; account stays PENDING_VERIFICATION", Exception = "IamException VERIFICATION_CODE_LOCKED")]
    public async Task FN001_02_UTCID05_FiveWrongCodesLockTheCode()
    {
        var registered = await Register();
        var code = _h.Sender.Sent[0].Token;
        var wrong = code == "000000" ? "111111" : "000000";
        for (var i = 0; i < 4; i++) await Expect.Failure(() => Verify(wrong), "INVALID_VERIFICATION_CODE");

        await Expect.Failure(() => Verify(wrong), "VERIFICATION_CODE_LOCKED");
        await Expect.Failure(() => Verify(code), "INVALID_VERIFICATION_CODE");
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, _h.Accounts.Accounts[registered.AccountId].Status);
    }

    [Fact, UnitCase("FN-001-02", "UTCID04", "B", Pre = "Last code issued 30 seconds ago (wait 1 minute)", Input = "resend", Return = "Nothing sent, no error")]
    public async Task FN001_02_UTCID04_ResendTooSoonIsSilent()
    {
        await Register();
        _h.Clock.Now = FixedClock.T0.AddSeconds(30);

        await Resend("new@bizconnect.test");

        Assert.Single(_h.Sender.Sent);
    }

}
