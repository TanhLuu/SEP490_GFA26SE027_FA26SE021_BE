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
        new RegisterAccountCommandHandler(_h.Accounts, _h.Hasher, _h.Tokens, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(new RegisterRequest { Email = email, Password = password, DisplayName = "Trần Thị B", Phone = phone }), default);

    private Task Verify(string token) =>
        new VerifyEmailCommandHandler(_h.Accounts, _h.Tokens, _h.AccountActions(), _h.Clock).Handle(new(new VerifyEmailRequest { Token = token }), default);

    private Task Resend(string email) => new ResendVerificationCommandHandler(_h.AccountActions()).Handle(new(new EmailRequest { Email = email }), default);

    // FN-001-01 Account registration
    [Fact, UnitCase("FN-001-01", "UTCID01", "N", Pre = "Email not registered yet", Input = "email=new@bizconnect.test; password=Password1!; phone=0912345678",
        Return = "Account PENDING_VERIFICATION; verification code emailed", Log = "AccountRegistered")]
    public async Task FN001_01_UTCID01_RegistersPendingAccount()
    {
        var result = await Register();

        Assert.Equal("PENDING_VERIFICATION", result.Status);
        Assert.Single(_h.Sender.Sent, s => s.Purpose == AccountActionTokenPurpose.EMAIL_VERIFICATION);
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

    [Fact, UnitCase("FN-001-01", "UTCID03", "A", Pre = "Email not registered yet", Input = "password=password1! (no uppercase)", Return = "No account created",
        Exception = "IamException PASSWORD_REQUIRES_UPPERCASE")]
    public async Task FN001_01_UTCID03_WeakPasswordIsRejected()
    {
        await Expect.Failure(() => Register(password: "password1!"), "PASSWORD_REQUIRES_UPPERCASE");
        Assert.Empty(_h.Accounts.Accounts);
    }

    [Fact, UnitCase("FN-001-01", "UTCID04", "B", Pre = "Email not registered yet", Input = "password=Pass1!aa (8 characters, the minimum)", Return = "Account created")]
    public async Task FN001_01_UTCID04_MinimumLengthPasswordIsAccepted() => Assert.Equal("PENDING_VERIFICATION", (await Register(password: "Pass1!aa")).Status);

    [Fact, UnitCase("FN-001-01", "UTCID05", "A", Pre = "Email not registered yet", Input = "phone=091234567 (9 digits)", Return = "No account created", Exception = "IamException INVALID_PHONE")]
    public Task FN001_01_UTCID05_InvalidPhoneIsRejected() => Expect.Failure(() => Register(phone: "091234567"), "INVALID_PHONE");

    // FN-001-02 Verify email and resend code
    [Fact, UnitCase("FN-001-02", "UTCID01", "N", Pre = "Account PENDING_VERIFICATION with its verification code", Input = "code from the email",
        Return = "Account ACTIVE; email verified at T0", Log = "AccountEmailVerified")]
    public async Task FN001_02_UTCID01_VerifyActivatesAccount()
    {
        var registered = await Register();

        await Verify(_h.Sender.Sent[0].Token);

        var account = _h.Accounts.Accounts[registered.AccountId];
        Assert.Equal(AccountStatus.ACTIVE, account.Status);
        Assert.Equal(FixedClock.T0, account.EmailVerifiedAt);
    }

    [Fact, UnitCase("FN-001-02", "UTCID02", "A", Pre = "Code already used once", Input = "same code again", Return = "Unchanged", Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN001_02_UTCID02_CodeWorksOnce()
    {
        await Register();
        var token = _h.Sender.Sent[0].Token;
        await Verify(token);

        await Expect.Failure(() => Verify(token), "INVALID_ACTION_TOKEN");
    }

    [Fact, UnitCase("FN-001-02", "UTCID03", "B", Pre = "Code issued 24 hours ago (valid 24h)", Input = "code at exactly its expiry", Return = "Still PENDING_VERIFICATION",
        Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN001_02_UTCID03_CodeExpiresAfter24Hours()
    {
        var registered = await Register();
        _h.Clock.Now = FixedClock.T0.AddHours(24);

        await Expect.Failure(() => Verify(_h.Sender.Sent[0].Token), "INVALID_ACTION_TOKEN");
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, _h.Accounts.Accounts[registered.AccountId].Status);
    }

    [Fact, UnitCase("FN-001-02", "UTCID04", "N", Pre = "Last code issued 2 minutes ago", Input = "resend", Return = "Old code invalidated; new code sent")]
    public async Task FN001_02_UTCID04_ResendIssuesNewCode()
    {
        await Register();
        _h.Clock.Now = FixedClock.T0.AddMinutes(2);

        await Resend("new@bizconnect.test");

        Assert.Equal(2, _h.Sender.Sent.Count);
        Assert.NotNull(_h.Accounts.Tokens[0].InvalidatedAt);
    }

    [Fact, UnitCase("FN-001-02", "UTCID05", "B", Pre = "Last code issued 30 seconds ago (wait 1 minute)", Input = "resend", Return = "Nothing sent, no error")]
    public async Task FN001_02_UTCID05_ResendTooSoonIsSilent()
    {
        await Register();
        _h.Clock.Now = FixedClock.T0.AddSeconds(30);

        await Resend("new@bizconnect.test");

        Assert.Single(_h.Sender.Sent);
    }

    [Fact, UnitCase("FN-001-02", "UTCID06", "A", Pre = "No code with this value", Input = "well-formed 43-character code never issued", Return = "Nothing changed",
        Exception = "IamException INVALID_ACTION_TOKEN")]
    public Task FN001_02_UTCID06_UnknownCodeIsRejected() => Expect.Failure(() => Verify(new string('a', 43)), "INVALID_ACTION_TOKEN");

    [Fact, UnitCase("FN-001-02", "UTCID07", "B", Pre = "Account PENDING_VERIFICATION", Input = "code of 42 characters (required 43)", Return = "Still PENDING_VERIFICATION",
        Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN001_02_UTCID07_ShortCodeIsRejected()
    {
        var registered = await Register();

        await Expect.Failure(() => Verify(_h.Sender.Sent[0].Token[..42]), "INVALID_ACTION_TOKEN");
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, _h.Accounts.Accounts[registered.AccountId].Status);
    }

    [Fact, UnitCase("FN-001-02", "UTCID08", "A", Pre = "No account with this email", Input = "resend for unknown@bizconnect.test", Return = "Nothing sent, no error")]
    public async Task FN001_02_UTCID08_ResendToUnknownEmailIsSilent()
    {
        await Resend("unknown@bizconnect.test");

        Assert.Empty(_h.Sender.Sent);
        Assert.Empty(_h.Accounts.Tokens);
    }
}
