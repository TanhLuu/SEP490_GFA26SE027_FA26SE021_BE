using BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration.Commands.ChangeAccountState;

/// <summary>
/// An administrator must act on the current account version. Reject conflicting changes and stale requests.
/// </summary>
[Trait("Scope", "Core")]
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

    [Trait("Type", "N")]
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

    [Trait("Type", "A")]
    [Fact]
    public async Task AlreadyLockedIsRejected()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test", status: AccountStatus.SUSPENDED);
        await Expect.Failure(() => Change(target.AccountId, "suspend"), "INVALID_ACCOUNT_STATE_TRANSITION");
        Assert.Empty(_h.Accounts.SessionRevocations);
        Assert.Empty(_h.Accounts.Events);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task StaleVersion()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => Change(_h.Accounts.Seed("user@bizconnect.test").AccountId, "suspend", version: 1), "CONCURRENCY_CONFLICT");
    }
}
