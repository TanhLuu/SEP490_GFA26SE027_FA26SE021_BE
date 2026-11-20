using BizConnect.IAM.Application.Features.Accounts.Commands.RegisterAccount;
using BizConnect.IAM.Application.Features.Accounts.Commands.VerifyEmail;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands.VerifyEmail;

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

    private void Grant(string permission) => _h.Authorization.Allow(permission, new(ScopeType.PLATFORM, null));
    private FakeAdminStore Store => new(_h.Accounts);

    private Task<AdminAccountView> Change(Guid id, string action, string reason = "Vi phạm điều khoản", long version = 0) =>
        new ChangeAccountStateCommandHandler(_h.Rbac, Store, _h.Accounts, _h.LastAdmin, _h.AdminActions(_sa), _h.Clock)
            .Handle(new(id, action, new AdminActionRequest { Reason = reason, Version = version }), default);

    [Fact]
    public async Task CodeWorksOnce()
    {
        await Register();
        var token = _h.Sender.Sent[0].Token;
        await Verify(token);

        await Expect.Failure(() => Verify(token), "INVALID_VERIFICATION_CODE");
    }

    [Fact]
    public async Task CodeExpiresAfter24Hours()
    {
        var registered = await Register();
        _h.Clock.Now = FixedClock.T0.AddHours(24);

        await Expect.Failure(() => Verify(_h.Sender.Sent[0].Token), "INVALID_VERIFICATION_CODE");
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, _h.Accounts.Accounts[registered.AccountId].Status);
    }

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

    [Fact]
    public async Task EmailVerificationCannotUndoALock()
    {
        Grant("iam.accounts.manage");
        var target = await new RegisterAccountCommandHandler(_h.Accounts, _h.Hasher, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(new RegisterRequest { Email = "pending@bizconnect.test", Password = "Password1!", DisplayName = "Pending account" }), default);
        var code = Assert.Single(_h.Sender.Sent).Token;

        Assert.Equal("SUSPENDED", (await Change(target.AccountId, "suspend")).Status);
        await Expect.Failure(() => new VerifyEmailCommandHandler(_h.Accounts, _h.AccountActions(), _h.Clock)
            .Handle(new(new VerifyEmailRequest { Email = "pending@bizconnect.test", Code = code }), default), "INVALID_VERIFICATION_CODE");
        Assert.Equal(AccountStatus.SUSPENDED, _h.Accounts.Accounts[target.AccountId].Status);
        Assert.Null(_h.Accounts.Accounts[target.AccountId].EmailVerifiedAt);
        Assert.Null(Assert.Single(_h.Accounts.Tokens).ConsumedAt);
    }
}
