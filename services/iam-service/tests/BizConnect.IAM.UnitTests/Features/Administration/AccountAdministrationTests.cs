using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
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

    [Fact, UnitCase("FN-007-01", "UTCID02", "N", Pre = "SA may read accounts", Input = "status SUSPENDED", Return = "Only suspended accounts")]
    public async Task FN007_01_UTCID02_FiltersByStatus()
    {
        Grant("iam.accounts.read");
        _h.Accounts.Seed("b@bizconnect.test", status: AccountStatus.SUSPENDED);

        Assert.Equal("SUSPENDED", Assert.Single((await List(status: AccountStatus.SUSPENDED)).Items).Status);
    }

    [Fact, UnitCase("FN-007-01", "UTCID03", "A", Pre = "Caller may not read accounts", Input = "list all", Return = "No data", Exception = "IamException FORBIDDEN")]
    public Task FN007_01_UTCID03_NeedsReadPermission() => Expect.Failure(() => List(), "FORBIDDEN");

    [Fact, UnitCase("FN-007-01", "UTCID04", "B", Pre = "SA may read accounts", Input = "search of 321 characters (max 320)", Return = "No data", Exception = "IamException INVALID_ACCOUNT_FILTER")]
    public Task FN007_01_UTCID04_SearchOver320IsRejected()
    {
        Grant("iam.accounts.read");
        return Expect.Failure(() => List(new string('a', 321)), "INVALID_ACCOUNT_FILTER");
    }

    [Fact, UnitCase("FN-007-01", "UTCID05", "A", Pre = "SA may read accounts", Input = "detail of unknown account", Return = "No detail", Exception = "IamException ACCOUNT_NOT_FOUND")]
    public Task FN007_01_UTCID05_UnknownAccount()
    {
        Grant("iam.accounts.read");
        return Expect.Failure(() => new GetAdminAccountQueryHandler(Store, _h.AdminActions(_sa), _h.Clock).Handle(new(Guid.NewGuid()), default), "ACCOUNT_NOT_FOUND");
    }

    // FN-007-02 Suspend, reactivate or deactivate an account
    [Fact, UnitCase("FN-007-02", "UTCID01", "N", Pre = "SA may manage accounts; target ACTIVE (version 0)", Input = "suspend with a reason", Return = "SUSPENDED; sessions revoked",
        Log = "AccountSuspended")]
    public async Task FN007_02_UTCID01_Suspends()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test");

        Assert.Equal("SUSPENDED", (await Change(target.AccountId, "suspend")).Status);
        Assert.Contains(target.AccountId, _h.Accounts.SessionRevocations);
    }

    [Fact, UnitCase("FN-007-02", "UTCID02", "N", Pre = "Target SUSPENDED with 3 failed sign-ins", Input = "reactivate", Return = "ACTIVE; failure counter reset", Log = "AccountReactivated")]
    public async Task FN007_02_UTCID02_Reactivates()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test", status: AccountStatus.SUSPENDED);
        _h.Accounts.States[target.AccountId].FailedLoginCount = 3;

        Assert.Equal("ACTIVE", (await Change(target.AccountId, "reactivate", "Đã xác minh")).Status);
        Assert.Equal(0, _h.Accounts.States[target.AccountId].FailedLoginCount);
    }

    [Fact, UnitCase("FN-007-02", "UTCID03", "A", Pre = "Target DEACTIVATED", Input = "suspend", Return = "Unchanged", Exception = "IamException INVALID_ACCOUNT_STATE_TRANSITION")]
    public Task FN007_02_UTCID03_DeactivatedIsFinal()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => Change(_h.Accounts.Seed("user@bizconnect.test", status: AccountStatus.DEACTIVATED).AccountId, "suspend"), "INVALID_ACCOUNT_STATE_TRANSITION");
    }

    [Fact, UnitCase("FN-007-02", "UTCID04", "A", Pre = "Target ACTIVE", Input = "suspend with a blank reason", Return = "Unchanged", Exception = "IamException ADMIN_REASON_REQUIRED")]
    public Task FN007_02_UTCID04_ReasonIsRequired()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => Change(_h.Accounts.Seed("user@bizconnect.test").AccountId, "suspend", " "), "ADMIN_REASON_REQUIRED");
    }

    [Fact, UnitCase("FN-007-02", "UTCID05", "A", Pre = "SA", Input = "deactivate own account", Return = "Unchanged", Exception = "IamException CANNOT_CHANGE_OWN_ADMIN_STATE")]
    public Task FN007_02_UTCID05_CannotDeactivateSelf()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => Change(_sa.AccountId, "deactivate"), "CANNOT_CHANGE_OWN_ADMIN_STATE");
    }

    [Fact, UnitCase("FN-007-02", "UTCID06", "A", Pre = "Target is the last usable Super Admin", Input = "suspend", Return = "Unchanged", Exception = "IamException LAST_SUPER_ADMIN")]
    public Task FN007_02_UTCID06_LastSuperAdminIsKept()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("sa2@bizconnect.test");
        _h.LastAdmin.LastAdmin = target.AccountId;
        return Expect.Failure(() => Change(target.AccountId, "suspend"), "LAST_SUPER_ADMIN");
    }

    [Fact, UnitCase("FN-007-02", "UTCID07", "B", Pre = "Target at version 0", Input = "version 1 (stale copy)", Return = "Unchanged", Exception = "IamException CONCURRENCY_CONFLICT")]
    public Task FN007_02_UTCID07_StaleVersion()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => Change(_h.Accounts.Seed("user@bizconnect.test").AccountId, "suspend", version: 1), "CONCURRENCY_CONFLICT");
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

    [Fact, UnitCase("FN-007-03", "UTCID02", "A", Pre = "Caller may not force sign-out", Input = "force sign-out", Return = "Nothing revoked", Exception = "IamException FORBIDDEN")]
    public async Task FN007_03_UTCID02_NeedsPermission()
    {
        await Expect.Failure(() => ForceRevoke(_h.Accounts.Seed("user@bizconnect.test").AccountId), "FORBIDDEN");
        Assert.Empty(_h.Accounts.SessionRevocations);
    }

    [Fact, UnitCase("FN-007-03", "UTCID03", "B", Pre = "SA may force sign-out", Input = "reason of 501 characters (max 500)", Return = "Nothing revoked", Exception = "IamException INVALID_REVOKE_REASON")]
    public Task FN007_03_UTCID03_ReasonOver500IsRejected()
    {
        Grant("iam.sessions.force_revoke");
        return Expect.Failure(() => ForceRevoke(_h.Accounts.Seed("user@bizconnect.test").AccountId, new string('r', 501)), "INVALID_REVOKE_REASON");
    }
}
