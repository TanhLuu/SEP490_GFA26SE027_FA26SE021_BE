using BizConnect.IAM.Application.Features.Authorization.Commands.RevokeRoleAssignment;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Commands.RevokeRoleAssignment;

/// <summary>
/// Revocation requires the current assignment version so a stale request cannot revoke newer access.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RevokeRoleAssignmentCommandHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    private Task<AssignmentView> Revoke(Guid assignment, string reason = "Nghỉ việc", long? version = 0) =>
        new RevokeRoleAssignmentCommandHandler(H.Rbac, _w.Roles(), H.Scopes, H.Clock).Handle(new(assignment, new RevokeRoleRequest { Reason = reason, Version = version }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RevokesStaffAccess()
    {
        var created = await _w.CreateStaff();

        Assert.Equal("REVOKED", (await _w.RevokeAssignment(created.AssignmentId)).Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleRevokeIsRejected()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Revoke(created.AssignmentId, version: 1), "CONCURRENCY_CONFLICT");
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RevokeNeedsVersion()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Revoke(created.AssignmentId, version: null), "VERSION_REQUIRED");
    }
}
