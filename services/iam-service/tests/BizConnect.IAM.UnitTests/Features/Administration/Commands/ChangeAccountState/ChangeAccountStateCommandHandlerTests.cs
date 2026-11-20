using BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration.Commands.ChangeAccountState;

public sealed class ChangeAccountStateCommandHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _sa;

    public ChangeAccountStateCommandHandlerTests() => _sa = new FakeCurrent(_h.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());

    private void Grant(string permission) => _h.Authorization.Allow(permission, new(ScopeType.PLATFORM, null));
    private FakeAdminStore Store => new(_h.Accounts);

    private Task<AdminAccountView> Change(Guid id, string action, string reason = "Vi phạm điều khoản", long version = 0) =>
        new ChangeAccountStateCommandHandler(_h.Rbac, Store, _h.Accounts, _h.LastAdmin, _h.AdminActions(_sa), _h.Clock)
            .Handle(new(id, action, new AdminActionRequest { Reason = reason, Version = version }), default);

    [Fact]
    public async Task Suspends()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test");
        var stamp = _h.Accounts.States[target.AccountId].SecurityStamp;

        Assert.Equal("SUSPENDED", (await Change(target.AccountId, "suspend")).Status);
        Assert.Contains(target.AccountId, _h.Accounts.SessionRevocations);
        Assert.NotEqual(stamp, _h.Accounts.States[target.AccountId].SecurityStamp);
        Assert.Contains("AccountLocked", _h.Accounts.EventTypes);
        Assert.Equal("Vi phạm điều khoản", target.StatusReason);
    }

    [Fact]
    public async Task AlreadyLockedIsRejected()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test", status: AccountStatus.SUSPENDED);
        await Expect.Failure(() => Change(target.AccountId, "suspend"), "INVALID_ACCOUNT_STATE_TRANSITION");
        Assert.Empty(_h.Accounts.SessionRevocations);
        Assert.Empty(_h.Accounts.Events);
    }

    [Fact]
    public Task StaleVersion()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => Change(_h.Accounts.Seed("user@bizconnect.test").AccountId, "suspend", version: 1), "CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task UnlocksWithoutRestoringOldSessions()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test", status: AccountStatus.SUSPENDED);
        var state = _h.Accounts.States[target.AccountId];
        var stamp = state.SecurityStamp;
        state.FailedLoginCount = 5;
        state.LockedUntil = FixedClock.T0.AddMinutes(15);

        Assert.Equal("ACTIVE", (await Change(target.AccountId, "reactivate")).Status);
        Assert.Equal(0, state.FailedLoginCount);
        Assert.Null(state.LockedUntil);
        Assert.NotEqual(stamp, state.SecurityStamp);
        Assert.Contains(target.AccountId, _h.Accounts.SessionRevocations);
        Assert.Contains("AccountUnlocked", _h.Accounts.EventTypes);
    }

    [Fact]
    public async Task UnlockingDoesNotVerifyEmail()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("pending@bizconnect.test", status: AccountStatus.SUSPENDED, verified: false);

        Assert.Equal("PENDING_VERIFICATION", (await Change(target.AccountId, "reactivate")).Status);
        Assert.Null(target.EmailVerifiedAt);
        await Expect.Failure(() => _h.Login(AuthFlow.Credentials(target.Email)), "EMAIL_VERIFICATION_REQUIRED");
        Assert.Empty(_h.Auth.Sessions);
    }

    [Fact]
    public async Task NeedsManagePermission()
    {
        var target = _h.Accounts.Seed("user@bizconnect.test");
        await Expect.Failure(() => Change(target.AccountId, "suspend"), "FORBIDDEN");
        Assert.Equal(AccountStatus.ACTIVE, target.Status);
        Assert.Empty(_h.Accounts.SessionRevocations);
    }

    [Fact]
    public async Task CannotLockSelf()
    {
        Grant("iam.accounts.manage");
        await Expect.Failure(() => Change(_sa.AccountId, "suspend"), "CANNOT_CHANGE_OWN_ADMIN_STATE");
        Assert.Empty(_h.Accounts.SessionRevocations);
    }

    [Fact]
    public async Task ProtectsLastSuperAdmin()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("other-sa@bizconnect.test");
        _h.LastAdmin.LastAdmin = target.AccountId;
        await Expect.Failure(() => Change(target.AccountId, "suspend"), "LAST_SUPER_ADMIN");
        Assert.Equal(AccountStatus.ACTIVE, target.Status);
        Assert.Empty(_h.Accounts.Events);
    }
}
