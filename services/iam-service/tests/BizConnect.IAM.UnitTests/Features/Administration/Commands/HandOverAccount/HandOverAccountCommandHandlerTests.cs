using BizConnect.IAM.Application.Features.Administration.Commands.HandOverAccount;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration.Commands.HandOverAccount;

public sealed class HandOverAccountCommandHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _sa;
    private readonly FakeLookups _lookups = new();
    private readonly FakeWelcomeSender _welcome = new();

    public HandOverAccountCommandHandlerTests() => _sa = new FakeCurrent(_h.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());

    private void Grant(string permission) => _h.Authorization.Allow(permission, new(ScopeType.PLATFORM, null));

    private Task<AccountHandoverResult> HandOver(Guid id, string reason = "Người đại diện nghỉ việc") =>
        new HandOverAccountCommandHandler(new FakeLedger(), _lookups, _h.Accounts, new FakeAdminStore(_h.Accounts), _h.Hasher, _h.Policy,
                _welcome, _h.Authorization, _sa, _h.AccountActions(), _h.Clock)
            .Handle(new(id, new AccountHandoverRequest { Reason = reason, Email = "new@abc.vn", DisplayName = "Người mới", Version = 0 }), default);

    private SystemRoleAssignmentService SystemRoles() => new(_h.Rbac, _h.Accounts, _h.Clock, _h.LastAdmin);

    [Fact]
    public async Task HandsOverLockedAccount()
    {
        Grant("iam.accounts.manage");
        var owner = _h.Accounts.Seed("ceo@abc.vn", status: AccountStatus.SUSPENDED);

        await HandOver(owner.AccountId);

        Assert.Equal("new@abc.vn", owner.Email);
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, owner.Status);
        Assert.Null(owner.EmailVerifiedAt);
        Assert.True(_h.Accounts.Credentials[owner.AccountId].MustChangePassword);
        Assert.Contains(owner.AccountId, _h.Accounts.SessionRevocations);
        Assert.Equal("new@abc.vn", _welcome.LastEmail);
    }

    [Fact]
    public Task NeedsManagePermission() => Expect.Failure(() => HandOver(_h.Accounts.Seed("ceo@abc.vn").AccountId), "FORBIDDEN");

    [Fact]
    public Task ReasonIsRequired()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => HandOver(_h.Accounts.Seed("ceo@abc.vn").AccountId, ""), "ADMIN_REASON_REQUIRED");
    }

    [Fact]
    public async Task SuperAdminIsNeverHandedOver()
    {
        Grant("iam.accounts.manage");
        var other = _h.Accounts.Seed("sa2@bizconnect.test");
        _lookups.SuperAdmin = other.AccountId;

        await Expect.Failure(() => HandOver(other.AccountId), "SUPER_ADMIN_HANDOVER_FORBIDDEN");
        Assert.Equal("sa2@bizconnect.test", other.Email);
    }

    [Fact]
    public Task RecipientEmailMustBeValid()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => new HandOverAccountCommandHandler(new FakeLedger(), _lookups, _h.Accounts, new FakeAdminStore(_h.Accounts), _h.Hasher, _h.Policy,
                _welcome, _h.Authorization, _sa, _h.AccountActions(), _h.Clock)
            .Handle(new(Guid.NewGuid(), new AccountHandoverRequest { Reason = "x", Email = "not-an-email", DisplayName = "Người mới", Version = 0 }), default), "INVALID_EMAIL");
    }

    [Fact]
    public Task UnverifiedAccountCannotHoldRole()
    {
        _h.Rbac.SeedSystem("ASSOCIATION_ADMIN");
        var holder = _h.Accounts.Seed("pending@hiephoi.vn", status: AccountStatus.PENDING_VERIFICATION, verified: false);
        return Expect.Failure(() => SystemRoles().GrantAsync(new SystemRoleGrant(holder.AccountId, "ASSOCIATION_ADMIN", ScopeType.TENANT, Guid.NewGuid(), RoleGrantSourceType.DOMAIN_EVENT)),
            "ACCOUNT_NOT_ELIGIBLE");
    }

    [Fact]
    public async Task RevokesPreviousAdministrator()
    {
        var role = _h.Rbac.SeedSystem("ASSOCIATION_ADMIN");
        var assignment = _h.Rbac.Assign(_h.Accounts.Seed("old-admin@hiephoi.vn").AccountId, role, ScopeType.TENANT, Guid.NewGuid());

        await SystemRoles().RevokeAsync(assignment.AssignmentId, RoleGrantSourceType.DOMAIN_EVENT, "Bàn giao");

        Assert.Equal(RoleAssignmentStatus.REVOKED, assignment.Status);
    }
}
