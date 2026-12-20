using BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Commands.PlatformTenantAccess;

/// <summary>
/// Preparation reserves the administrator without granting access. A stale lifecycle message must not undo
/// a later change.
/// </summary>
[Trait("Scope", "Core")]
public sealed class PlatformTenantAccessCommandHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeLedger _ledger = new();
    private readonly FakeRoleGrants _grants = new();
    private readonly FakeLookups _lookups;
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _admin;

    public PlatformTenantAccessCommandHandlerTests()
    {
        _lookups = new FakeLookups { Grants = _grants };
        _admin = _h.Accounts.Seed("aa@hiephoi.vn").AccountId;
    }

    private Task<PlatformTenantAccessResult> Send(string action, long version, Guid? account = null, Guid? commandId = null) =>
        new PlatformTenantAccessCommandHandler(_ledger, _lookups, _h.Accounts, _grants, _h.Clock)
            .Handle(new(commandId ?? Guid.NewGuid(), account ?? _admin, _tenant, version, action), default);

    [Fact]
    public async Task PrepareReservesAdministratorWithoutGrantingRole()
    {
        var result = await Send("PREPARE", 1);

        Assert.Equal(("PREPARED", false), (result.State, result.AlreadyApplied));
        Assert.Empty(_grants.Granted);
    }

    [Fact]
    public async Task ActivateAfterPrepareGrantsAssociationAdmin()
    {
        await Send("PREPARE", 1);

        var result = await Send("ACTIVATE", 2);

        Assert.Equal("ACTIVE", result.State);
        var grant = Assert.Single(_grants.Granted).Grant;
        Assert.Equal(("ASSOCIATION_ADMIN", ScopeType.TENANT, _tenant), (grant.RoleCode, grant.TargetScopeType, grant.TargetScopeId!.Value));
    }

    [Fact]
    public async Task RevokeRemovesActiveAdministrator()
    {
        await Send("PREPARE", 1);
        await Send("ACTIVATE", 2);

        var result = await Send("REVOKE", 3);

        Assert.Equal("REVOKED", result.State);
        Assert.Single(_grants.Revoked);
    }

    [Fact]
    public async Task OlderLifecycleVersionKeepsLatestState()
    {
        await Send("PREPARE", 1);
        await Send("ACTIVATE", 2);

        var result = await Send("PREPARE", 1);

        Assert.Equal(("ACTIVE", true), (result.State, result.AlreadyApplied));
        Assert.Single(_grants.Granted);
    }

    [Fact]
    public async Task SameCommandIsAppliedOnce()
    {
        var id = Guid.NewGuid();
        await Send("PREPARE", 1, commandId: id);

        var replay = await Send("PREPARE", 1, commandId: id);

        Assert.True(replay.AlreadyApplied);
        Assert.Single(_ledger.Inbox);
    }


}
