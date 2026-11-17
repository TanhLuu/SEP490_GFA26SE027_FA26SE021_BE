using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Accounts.Commands.RegisterAccount;
using BizConnect.IAM.Application.Features.Accounts.Commands.VerifyEmail;
using BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;
using BizConnect.IAM.Application.Features.Administration.Commands.ForceRevokeSessions;
using BizConnect.IAM.Application.Features.Administration.Queries.GetAdminAccount;
using BizConnect.IAM.Application.Features.Administration.Queries.ListAdminAccounts;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration;

/// <summary>Super Admin looks up, suspends/reactivates and signs out accounts.</summary>
public sealed class AccountAdministrationTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _sa;

    public AccountAdministrationTests() => _sa = new FakeCurrent(_h.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());

    private void Grant(string permission) => _h.Authorization.Allow(permission, new(ScopeType.PLATFORM, null));
    private FakeAdminStore Store => new(_h.Accounts);

    private Task<Page<AdminAccountView>> List(string? search = null, AccountStatus? status = null) =>
        new ListAdminAccountsQueryHandler(Store, _h.AdminActions(_sa), _h.Clock).Handle(new(search, status, null, null, 1, 20), default);

    private Task<AdminAccountView> Change(Guid id, string action, string reason = "Vi phạm điều khoản", long version = 0) =>
        new ChangeAccountStateCommandHandler(_h.Rbac, Store, _h.Accounts, _h.LastAdmin, _h.AdminActions(_sa), _h.Clock)
            .Handle(new(id, action, new AdminActionRequest { Reason = reason, Version = version }), default);

    private Task<ForceRevokeResult> ForceRevoke(Guid id, string reason = "Nghi lộ tài khoản") =>
        new ForceRevokeSessionsCommandHandler(_h.Rbac, Store, _h.Accounts, _h.AdminActions(_sa), _h.Clock).Handle(new(id, new AdminActionRequest { Reason = reason }), default);

    // FN-007-01 Look up account list and details
    [Fact, UnitCase("FN-007-01", "UTCID01", "N", Pre = "SA may read accounts; 3 accounts", Input = "list all", Return = "3 accounts")]
    public async Task FN007_01_UTCID01_ListsAccounts()
    {
        Grant("iam.accounts.read");
        _h.Accounts.Seed("a@bizconnect.test");
        _h.Accounts.Seed("b@bizconnect.test", status: AccountStatus.SUSPENDED);

        Assert.Equal(3, (await List()).Total);
    }

    [Fact, UnitCase("FN-007-01", "UTCID02", "A", Pre = "Caller may not read accounts", Input = "list all", Return = "No data", Exception = "IamException FORBIDDEN")]
    public Task FN007_01_UTCID02_NeedsReadPermission() => Expect.Failure(() => List(), "FORBIDDEN");

    // FN-007-02 Lock or unlock an account
    [Fact, UnitCase("FN-007-02", "UTCID01", "N", Pre = "SA may manage accounts; target ACTIVE (version 0)", Input = "suspend with a reason", Return = "SUSPENDED; sessions revoked",
        Log = "AccountLocked")]
    public async Task FN007_02_UTCID01_Suspends()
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

    [Fact, UnitCase("FN-007-02", "UTCID02", "A", Pre = "Target SUSPENDED", Input = "suspend again", Return = "Unchanged", Exception = "IamException INVALID_ACCOUNT_STATE_TRANSITION")]
    public async Task FN007_02_UTCID02_AlreadyLockedIsRejected()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test", status: AccountStatus.SUSPENDED);
        await Expect.Failure(() => Change(target.AccountId, "suspend"), "INVALID_ACCOUNT_STATE_TRANSITION");
        Assert.Empty(_h.Accounts.SessionRevocations);
        Assert.Empty(_h.Accounts.Events);
    }

    [Fact, UnitCase("FN-007-02", "UTCID03", "B", Pre = "Target at version 0", Input = "version 1 (stale copy)", Return = "Unchanged", Exception = "IamException CONCURRENCY_CONFLICT")]
    public Task FN007_02_UTCID03_StaleVersion()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => Change(_h.Accounts.Seed("user@bizconnect.test").AccountId, "suspend", version: 1), "CONCURRENCY_CONFLICT");
    }

    [Fact, UnitCase("FN-007-02", "UTCID04", "N", Pre = "Verified locked account; failed login counter and temporary lock", Input = "reactivate", Return = "ACTIVE; counter cleared; old sessions revoked", Log = "AccountUnlocked")]
    public async Task FN007_02_UTCID04_UnlocksWithoutRestoringOldSessions()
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

    [Fact, UnitCase("FN-007-02", "UTCID05", "N", Pre = "Pending account has a valid email code", Input = "lock then verify email", Return = "Stays SUSPENDED; email code cannot unlock the account", Log = "AccountLocked")]
    public async Task FN007_02_UTCID05_EmailVerificationCannotUndoALock()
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

    [Fact, UnitCase("FN-007-02", "UTCID06", "N", Pre = "Unverified locked account", Input = "reactivate then login", Return = "PENDING_VERIFICATION; login still requires email verification", Log = "AccountUnlocked")]
    public async Task FN007_02_UTCID06_UnlockingDoesNotVerifyEmail()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("pending@bizconnect.test", status: AccountStatus.SUSPENDED, verified: false);

        Assert.Equal("PENDING_VERIFICATION", (await Change(target.AccountId, "reactivate")).Status);
        Assert.Null(target.EmailVerifiedAt);
        await Expect.Failure(() => _h.Login(AuthFlow.Credentials(target.Email)), "EMAIL_VERIFICATION_REQUIRED");
        Assert.Empty(_h.Auth.Sessions);
    }

    [Fact, UnitCase("FN-007-02", "UTCID07", "A", Pre = "Caller cannot manage accounts", Input = "suspend", Return = "No state change or revocation", Exception = "IamException FORBIDDEN")]
    public async Task FN007_02_UTCID07_NeedsManagePermission()
    {
        var target = _h.Accounts.Seed("user@bizconnect.test");
        await Expect.Failure(() => Change(target.AccountId, "suspend"), "FORBIDDEN");
        Assert.Equal(AccountStatus.ACTIVE, target.Status);
        Assert.Empty(_h.Accounts.SessionRevocations);
    }

    [Fact, UnitCase("FN-007-02", "UTCID08", "A", Pre = "Caller may manage accounts", Input = "lock own account", Return = "Unchanged", Exception = "IamException CANNOT_CHANGE_OWN_ADMIN_STATE")]
    public async Task FN007_02_UTCID08_CannotLockSelf()
    {
        Grant("iam.accounts.manage");
        await Expect.Failure(() => Change(_sa.AccountId, "suspend"), "CANNOT_CHANGE_OWN_ADMIN_STATE");
        Assert.Empty(_h.Accounts.SessionRevocations);
    }

    [Fact, UnitCase("FN-007-02", "UTCID09", "A", Pre = "Target is the last effective SA", Input = "suspend", Return = "Unchanged", Exception = "IamException LAST_SUPER_ADMIN")]
    public async Task FN007_02_UTCID09_ProtectsLastSuperAdmin()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("other-sa@bizconnect.test");
        _h.LastAdmin.LastAdmin = target.AccountId;
        await Expect.Failure(() => Change(target.AccountId, "suspend"), "LAST_SUPER_ADMIN");
        Assert.Equal(AccountStatus.ACTIVE, target.Status);
        Assert.Empty(_h.Accounts.Events);
    }

    // FN-007-03 Revoke account sessions by administrative authority
    [Fact, UnitCase("FN-007-03", "UTCID01", "N", Pre = "SA may force sign-out; target has 2 open sessions", Input = "reason 'Nghi lộ tài khoản'", Return = "2 sessions revoked",
        Log = "AccountSessionsForceRevoked")]
    public async Task FN007_03_UTCID01_SignsOutEverywhere()
    {
        Grant("iam.sessions.force_revoke");
        var target = _h.Accounts.Seed("user@bizconnect.test");

        Assert.Equal(2, (await ForceRevoke(target.AccountId)).RevokedSessionCount);
        Assert.Contains(target.AccountId, _h.Accounts.SessionRevocations);
    }

}
