using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Administration.Commands.BootstrapSuperAdmin;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration.Commands.BootstrapSuperAdmin;

public sealed class BootstrapSuperAdminCommandHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeRoleGrants _grants = new();
    private readonly BootstrapSuperAdminOptions _options = new()
        { Enabled = true, Email = "root@bizconnect.test", InitialPassword = "Admin@12345", DisplayName = "Quản trị hệ thống" };

    public BootstrapSuperAdminCommandHandlerTests()
    {
        _h.LastAdmin.HasUsableSuperAdmin = false;
        _h.LastAdmin.HasAnySuperAdminAssignment = false;
    }

    private Task<BootstrapSuperAdminResult> Bootstrap() =>
        new BootstrapSuperAdminCommandHandler(_options, _h.Accounts, _grants, _h.Rbac, _h.LastAdmin, _h.Hasher, _h.Policy, _h.Clock)
            .Handle(new BootstrapSuperAdminCommand(), default);

    [Fact]
    public async Task CreatesFirstSuperAdminWithPasswordToChange()
    {
        Assert.Equal(BootstrapSuperAdminResult.Created, await Bootstrap());

        var account = Assert.Single(_h.Accounts.Accounts.Values);
        Assert.Equal("root@bizconnect.test", account.Email);
        Assert.Equal(AccountStatus.ACTIVE, account.Status);
        Assert.NotNull(account.EmailVerifiedAt);
        Assert.True(_h.Accounts.Credentials[account.AccountId].MustChangePassword);
        var grant = Assert.Single(_grants.Granted).Grant;
        Assert.Equal(("SUPER_ADMIN", ScopeType.PLATFORM, account.AccountId), (grant.RoleCode, grant.TargetScopeType, grant.AccountId));
    }

    [Fact]
    public async Task UsableSuperAdminSkipsBootstrap()
    {
        _h.LastAdmin.HasUsableSuperAdmin = true;

        Assert.Equal(BootstrapSuperAdminResult.ExistingAdmin, await Bootstrap());
        Assert.Empty(_h.Accounts.Accounts);
    }

    [Fact]
    public async Task DisabledBootstrapCreatesNothing()
    {
        _options.Enabled = false;

        Assert.Equal(BootstrapSuperAdminResult.Disabled, await Bootstrap());
        Assert.Empty(_grants.Granted);
    }

    [Fact]
    public async Task RevokedAdministratorIsNotRecreated()
    {
        _h.LastAdmin.HasAnySuperAdminAssignment = true;

        await Assert.ThrowsAsync<InvalidOperationException>(Bootstrap);
        Assert.Empty(_h.Accounts.Accounts);
    }

    [Fact]
    public async Task ExistingAccountIsNeverAdopted()
    {
        _h.Accounts.Seed("root@bizconnect.test");

        await Assert.ThrowsAsync<InvalidOperationException>(Bootstrap);
        Assert.Empty(_grants.Granted);
    }

    [Fact]
    public async Task WeakInitialPasswordIsRefused()
    {
        _options.InitialPassword = "short";

        await Assert.ThrowsAsync<InvalidOperationException>(Bootstrap);
        Assert.Empty(_h.Accounts.Accounts);
    }
}
