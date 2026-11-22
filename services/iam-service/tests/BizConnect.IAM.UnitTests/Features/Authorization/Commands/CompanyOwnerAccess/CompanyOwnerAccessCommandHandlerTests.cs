using BizConnect.IAM.Application.Features.Authorization.Commands.CompanyOwnerAccess;
using BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Commands.CompanyOwnerAccess;

public sealed class CompanyOwnerAccessCommandHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeLedger _ledger = new();
    private readonly FakeRoleGrants _grants = new();
    private readonly FakeLookups _lookups;
    private readonly Guid _company = Guid.NewGuid();
    private readonly Guid _owner;

    public CompanyOwnerAccessCommandHandlerTests()
    {
        _lookups = new FakeLookups { Grants = _grants };
        _owner = _h.Accounts.Seed("ceo@abc.vn").AccountId;
    }

    private Task<CompanyOwnerAccessResult> Activate(Guid? account = null, Guid? commandId = null, string action = "ACTIVATE", long version = 1) =>
        new CompanyOwnerAccessCommandHandler(_ledger, _lookups, _grants, _h.Clock)
            .Handle(new(commandId ?? Guid.NewGuid(), account ?? _owner, _company, version, action), default);

    [Fact]
    public async Task ApprovalGrantsBusinessOwner()
    {
        var result = await Activate();

        Assert.Equal(("ACTIVE", false), (result.State, result.AlreadyApplied));
        var grant = Assert.Single(_grants.Granted).Grant;
        Assert.Equal(("BUSINESS_OWNER", ScopeType.COMPANY, _company), (grant.RoleCode, grant.TargetScopeType, grant.TargetScopeId!.Value));
    }

    [Fact]
    public async Task ReplayDoesNotGrantTwice()
    {
        var id = Guid.NewGuid();
        await Activate(commandId: id);

        var replay = await Activate(commandId: id);

        Assert.True(replay.AlreadyApplied);
        Assert.Single(_grants.Granted);
    }

    [Fact]
    public async Task RevokedOwnerIsNotRestoredByLaterReplay()
    {
        var first = await Activate();
        await _grants.RevokeAsync(first.AssignmentId!.Value, RoleGrantSourceType.MANUAL, "Thu hồi");

        var replay = await Activate(version: 2);

        Assert.Equal(("INACTIVE", true), (replay.State, replay.AlreadyApplied));
        Assert.Single(_grants.Granted);
    }

    [Fact]
    public async Task CompanyKeepsOneOwnerAccount()
    {
        await Activate();

        await Expect.Failure(() => Activate(_h.Accounts.Seed("other@abc.vn").AccountId), "COMPANY_OWNER_CONFLICT");
    }

    [Fact]
    public async Task AccountReservedAsAssociationAdminCannotOwnCompany()
    {
        await new PlatformTenantAccessCommandHandler(_ledger, _lookups, _h.Accounts, _grants, _h.Clock)
            .Handle(new(Guid.NewGuid(), _owner, Guid.NewGuid(), 1, "PREPARE"), default);

        await Expect.Failure(() => Activate(), "ADMIN_PREPARATION_ALREADY_RESERVED");
        Assert.Empty(_grants.Granted);
    }

    [Theory]
    [InlineData("REVOKE", 1)]
    [InlineData("ACTIVATE", 0)]
    public Task InvalidCommandIsRejected(string action, long version) =>
        Expect.Failure(() => Activate(action: action, version: version), "INVALID_COMPANY_OWNER_COMMAND");
}
