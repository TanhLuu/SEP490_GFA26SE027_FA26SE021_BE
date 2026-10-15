using System.Reflection;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class SuperAdminBootstrapTests
{
    [Theory]
    [InlineData(true, true, true, "ExistingAdmin")]
    [InlineData(false, false, false, "Disabled")]
    [InlineData(false, true, false, "Disabled")]
    [InlineData(false, true, true, "REFUSED")]
    [InlineData(false, false, true, "Created")]
    public async Task Bootstrap_is_first_admin_only_and_never_promotes_or_resets_existing_accounts(
        bool usable, bool historical, bool enabled, string expected)
    {
        Account? created = null; PasswordCredential? credential = null; SystemRoleGrant? granted = null;
        var options = new BootstrapSuperAdminOptions { Enabled = enabled, Email = "operator@example.test", DisplayName = "Operator", InitialPassword = "Operator-Sample42!" };
        var guard = InitialPasswordTests.Port.Create<ILastSuperAdminGuard>((m, _) => m.Name switch
        {
            "HasUsableSuperAdminAsync" => Task.FromResult(usable),
            "HasAnySuperAdminAssignmentAsync" => Task.FromResult(historical),
            _ => throw new InvalidOperationException("Unexpected guard operation")
        });
        var store = InitialPasswordTests.Port.Create<IAuthorizationStore>((m, a) => m.Name switch
        {
            "TransactionAsync" => ((Delegate)a[0]!).DynamicInvoke(a[1]),
            "FlushAsync" => Task.CompletedTask,
            _ => throw new InvalidOperationException("Unexpected authorization operation")
        });
        var accounts = InitialPasswordTests.Port.Create<IAccountLifecycleStore>((m, a) =>
        {
            if (m.Name == "FindByEmailAsync") return Task.FromResult<Account?>(null);
            if (m.Name == "AddRegistration") { created = (Account)a[0]!; credential = (PasswordCredential)a[2]!; return null; }
            throw new InvalidOperationException("Unexpected account operation");
        });
        var assignments = InitialPasswordTests.Port.Create<ISystemRoleAssignmentService>((m, a) =>
        {
            Assert.Equal("GrantAsync", m.Name); granted = (SystemRoleGrant)a[0]!;
            return Task.FromResult<AssignmentView>(null!);
        });
        var hasher = InitialPasswordTests.Port.Create<IPasswordHasher>((m, _) => m.Name switch
        {
            "HashPassword" => "opaque-adaptive-hash", "get_Algorithm" => "TEST_ONLY", _ => throw new InvalidOperationException()
        });
        var service = new SuperAdminBootstrapService(options, accounts, assignments, store, guard, hasher, new(new()), TimeProvider.System);
        if (expected == "REFUSED") await Assert.ThrowsAsync<InvalidOperationException>(() => service.RunAsync());
        else Assert.Equal(expected, (await service.RunAsync()).ToString());
        if (expected != "Created") { Assert.Null(created); Assert.Null(credential); Assert.Null(granted); return; }
        Assert.True(credential!.MustChangePassword);
        Assert.NotEqual(options.InitialPassword, credential.PasswordHash);
        Assert.Equal(AccountCreationSource.BOOTSTRAP, created!.CreationSource);
        Assert.Equal(AccountStatus.ACTIVE, created.Status); Assert.NotNull(created.EmailVerifiedAt);
        Assert.Equal(created.AccountId, granted!.AccountId); Assert.Equal("SUPER_ADMIN", granted.RoleCode);
        Assert.Equal(ScopeType.PLATFORM, granted.TargetScopeType); Assert.Null(granted.TargetScopeId);
        Assert.Equal(RoleGrantSourceType.BOOTSTRAP, granted.Source);
    }
}
