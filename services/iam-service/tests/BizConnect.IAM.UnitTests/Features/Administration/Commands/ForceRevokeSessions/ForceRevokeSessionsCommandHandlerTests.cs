using BizConnect.IAM.Application.Features.Administration.Commands.ForceRevokeSessions;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration.Commands.ForceRevokeSessions;

/// <summary>
/// Revocation applies to all sessions of the target account. Check both the reported count and the account
/// sent to the store.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ForceRevokeSessionsCommandHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _sa;

    public ForceRevokeSessionsCommandHandlerTests() => _sa = new FakeCurrent(_h.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());

    private void Grant(string permission) => _h.Authorization.Allow(permission, new(ScopeType.PLATFORM, null));
    private FakeAdminStore Store => new(_h.Accounts);

    private Task<ForceRevokeResult> ForceRevoke(Guid id, string reason = "Nghi lộ tài khoản") =>
        new ForceRevokeSessionsCommandHandler(_h.Rbac, Store, _h.Accounts, _h.AdminActions(_sa), _h.Clock).Handle(new(id, new AdminActionRequest { Reason = reason }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task SignsOutEverywhere()
    {
        Grant("iam.sessions.force_revoke");
        var target = _h.Accounts.Seed("user@bizconnect.test");

        Assert.Equal(2, (await ForceRevoke(target.AccountId)).RevokedSessionCount);
        Assert.Contains(target.AccountId, _h.Accounts.SessionRevocations);
    }
}
