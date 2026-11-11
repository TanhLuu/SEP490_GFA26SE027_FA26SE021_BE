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

    [Fact, UnitCase("FN-007-01", "UTCID02", "A", Pre = "Caller may not read accounts", Input = "list all", Return = "No data", Exception = "IamException FORBIDDEN")]
    public Task FN007_01_UTCID02_NeedsReadPermission() => Expect.Failure(() => List(), "FORBIDDEN");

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

    [Fact, UnitCase("FN-007-02", "UTCID02", "A", Pre = "Target DEACTIVATED", Input = "suspend", Return = "Unchanged", Exception = "IamException INVALID_ACCOUNT_STATE_TRANSITION")]
    public Task FN007_02_UTCID02_DeactivatedIsFinal()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => Change(_h.Accounts.Seed("user@bizconnect.test", status: AccountStatus.DEACTIVATED).AccountId, "suspend"), "INVALID_ACCOUNT_STATE_TRANSITION");
    }

    [Fact, UnitCase("FN-007-02", "UTCID03", "B", Pre = "Target at version 0", Input = "version 1 (stale copy)", Return = "Unchanged", Exception = "IamException CONCURRENCY_CONFLICT")]
    public Task FN007_02_UTCID03_StaleVersion()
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

}
