using BizConnect.IAM.Application.Features.Accounts.Commands.RegisterAccount;
using BizConnect.IAM.Application.Features.Accounts.Commands.VerifyEmail;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands.VerifyEmail;

/// <summary>
/// A verification code is single-use, expires after 24 hours and locks after five incorrect attempts.
/// </summary>
[Trait("Scope", "Core")]
public sealed class VerifyEmailCommandHandlerTests
{
    private readonly IamHarness _h = new();

    private Task<RegisteredAccount> Register(string email = "new@bizconnect.test", string password = "Password1!", string? phone = "0912345678") =>
        new RegisterAccountCommandHandler(_h.Accounts, _h.Hasher, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(new RegisterRequest { Email = email, Password = password, DisplayName = "Trần Thị B", Phone = phone }), default);

    private Task Verify(string code, string email = "new@bizconnect.test") =>
        new VerifyEmailCommandHandler(_h.Accounts, _h.AccountActions(), _h.Clock).Handle(new(new VerifyEmailRequest { Email = email, Code = code }), default);
    private readonly FakeCurrent _sa;

    public VerifyEmailCommandHandlerTests() => _sa = new FakeCurrent(_h.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());

    [Trait("Type", "N")]
    [Fact]
    public async Task CodeWorksOnce()
    {
        await Register();
        var token = _h.Sender.Sent[0].Token;
        await Verify(token);

        await Expect.Failure(() => Verify(token), "INVALID_VERIFICATION_CODE");
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task CodeExpiresAfter24Hours()
    {
        var registered = await Register();
        _h.Clock.Now = FixedClock.T0.AddHours(24);

        await Expect.Failure(() => Verify(_h.Sender.Sent[0].Token), "INVALID_VERIFICATION_CODE");
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, _h.Accounts.Accounts[registered.AccountId].Status);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task FiveWrongCodesLockTheCode()
    {
        var registered = await Register();
        var code = _h.Sender.Sent[0].Token;
        var wrong = code == "000000" ? "111111" : "000000";
        for (var i = 0; i < 4; i++) await Expect.Failure(() => Verify(wrong), "INVALID_VERIFICATION_CODE");

        await Expect.Failure(() => Verify(wrong), "VERIFICATION_CODE_LOCKED");
        await Expect.Failure(() => Verify(code), "INVALID_VERIFICATION_CODE");
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, _h.Accounts.Accounts[registered.AccountId].Status);
    }
}
