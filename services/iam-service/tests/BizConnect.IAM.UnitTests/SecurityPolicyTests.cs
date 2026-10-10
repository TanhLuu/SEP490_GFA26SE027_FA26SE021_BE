using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class SecurityPolicyTests
{
    private readonly PasswordPolicy policy = new(new());

    [Fact] public void Invalid_password_composition_is_rejected()
    {
        foreach (var password in new[] { "Short1!", "lowercase42!", "UPPERCASE42!", "NoDigitsHere!", "NoSpecial42 ", "Àbcdefghi42!", "ABCDEFĞHI42!", "Abcdefghi١!" })
            Assert.Throws<IamException>(() => policy.Validate(password));
    }

    [Fact] public void Password_policy_accepts_valid_input_and_exact_length_boundaries()
    {
        policy.Validate(" StrongPass42! ");
        policy.Validate("Abcdefg12!");
        policy.Validate("Aa1!" + new string('x', 124));
        Assert.Equal("PASSWORD_TOO_SHORT", Assert.Throws<IamException>(() => policy.Validate("Abcdef12!")).Code);
        Assert.Equal("PASSWORD_TOO_LONG", Assert.Throws<IamException>(() => policy.Validate("Aa1!" + new string('x', 125))).Code);
        policy.Validate(" Abcde12! ");
        Assert.Equal("PASSWORD_TOO_SHORT", Assert.Throws<IamException>(() => policy.Validate(" Abcde12! ".Trim())).Code);
    }

    [Fact] public void Email_validation_normalizes_canonical_input_and_rejects_unsafe_formats()
    {
        Assert.Equal("person@example.test", AccountValidation.Email(" Person@Example.Test "));
        foreach (var email in new[] { "", "invalid", "Name <a@example.test>", "a\r\n@example.test", new string('x', 321) })
            Assert.Throws<IamException>(() => AccountValidation.Email(email));
    }

    [Fact] public void System_roles_accept_only_their_scope()
    {
        foreach (var (code, expected) in new[] { ("SUPER_ADMIN", ScopeType.PLATFORM), ("ASSOCIATION_ADMIN", ScopeType.TENANT), ("BUSINESS_OWNER", ScopeType.COMPANY) })
            foreach (var type in Enum.GetValues<ScopeType>())
                Assert.Equal(type == expected, ScopeRules.SystemCompatible(code, new(type, type == ScopeType.PLATFORM ? null : Guid.NewGuid())));
    }

    private sealed class NoRelationship : IScopeRelationshipValidator
    { public Task<bool> IsUnitWithinTenantAsync(Guid unit, Guid tenant, CancellationToken ct) => Task.FromResult(false); }

    [Fact] public async Task Custom_roles_reject_reserved_codes_cross_scope_and_unverified_inheritance()
    {
        Assert.Equal("FINANCE_01", ScopeRules.RoleCode(" finance_01 "));
        foreach (var code in new[] { "super_admin", " ASSOCIATION_ADMIN ", "business_owner", "", "a-b" })
            Assert.Throws<IamException>(() => ScopeRules.RoleCode(code));
        var rules = new ScopeRules(new NoRelationship());
        foreach (var owner in Enum.GetValues<OwnerScopeType>())
        {
            var id = Guid.NewGuid(); var target = owner == OwnerScopeType.TENANT ? ScopeType.TENANT : ScopeType.COMPANY;
            var role = new Role { Code = "STAFF", Name = "Staff", RoleType = RoleType.CUSTOM, OwnerScopeType = owner, OwnerScopeId = id };
            Assert.Equal(owner == OwnerScopeType.TENANT, await rules.CompatibleAsync(role, new(target, id), default));
            Assert.False(await rules.CompatibleAsync(role, new(target, Guid.NewGuid()), default));
            Assert.False(await rules.CompatibleAsync(role, new(ScopeType.UNIT, Guid.NewGuid()), default));
        }
    }

    [Fact] public async Task Permission_delegation_rejects_unowned_and_platform_only_authority_before_writes()
    {
        var role = new Role { RoleId = Guid.NewGuid(), Code = "STAFF", Name = "Staff", RoleType = RoleType.CUSTOM,
            OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = Guid.NewGuid(), Version = 0 };
        var permissions = new[]
        {
            new PermissionView("iam.role_assignments.manage", "Manage staff", null, "iam-service", true, new[] { ScopeType.TENANT }, "ACTIVE"),
            new PermissionView("iam.roles.manage", "Manage roles", null, "iam-service", true, new[] { ScopeType.TENANT }, "ACTIVE"),
            new PermissionView("iam.role_permissions.manage", "Manage role permissions", null, "iam-service", true, new[] { ScopeType.TENANT }, "ACTIVE"),
            new PermissionView("iam.accounts.manage", "Manage accounts", null, "iam-service", false, new[] { ScopeType.PLATFORM }, "ACTIVE")
        };
        var store = new DelegationStore(role, permissions);
        var accounts = new NoAccountWrites();
        // Owning a PLATFORM-only permission cannot make it CUSTOM-assignable.
        var actor = new TestActor(Guid.NewGuid(), Guid.NewGuid());
        var authorization = new OwnedPermissions("iam.roles.read", "iam.roles.manage", "iam.role_permissions.manage", "iam.accounts.manage");
        var service = new RoleManagementService(store, accounts, authorization, actor, new ScopeRules(new NoRelationship()), new FixedClock());
        var unowned = await Assert.ThrowsAsync<IamException>(() => service.ReplacePermissionsAsync(role.RoleId,
            new() { Version = role.Version, PermissionCodes = new() { "iam.role_assignments.manage" } }));
        Assert.Equal("FORBIDDEN", unowned.Code);
        foreach (var code in new[] { "iam.roles.manage", "iam.role_permissions.manage" })
        {
            var reserved = await Assert.ThrowsAsync<IamException>(() => service.ReplacePermissionsAsync(role.RoleId,
                new() { Version = role.Version, PermissionCodes = new() { code } }));
            Assert.Equal("PERMISSION_NOT_ASSIGNABLE", reserved.Code);
        }
        var platform = await Assert.ThrowsAsync<IamException>(() => service.ReplacePermissionsAsync(role.RoleId,
            new() { Version = role.Version, PermissionCodes = new() { "iam.accounts.manage" } }));
        Assert.Equal("PERMISSION_NOT_ASSIGNABLE", platform.Code);
        Assert.Equal(0, store.PermissionWrites);
        Assert.Equal(0, accounts.Events);
    }

    [Fact] public void Account_transitions_require_valid_state_verified_email_and_reason()
    {
        Assert.Equal(AccountStatus.SUSPENDED, AccountAdministrationRules.Transition(AccountStatus.ACTIVE, "suspend", true));
        Assert.Equal(AccountStatus.ACTIVE, AccountAdministrationRules.Transition(AccountStatus.SUSPENDED, "reactivate", true));
        Assert.Equal(AccountStatus.ACTIVE, AccountAdministrationRules.Transition(AccountStatus.DEACTIVATED, "reactivate", true));
        Assert.Equal("ACCOUNT_NOT_VERIFIED", Assert.Throws<IamException>(() => AccountAdministrationRules.Transition(AccountStatus.DEACTIVATED, "reactivate", false)).Code);
        Assert.Throws<IamException>(() => AccountAdministrationRules.Transition(AccountStatus.ACTIVE, "reactivate", true));
        Assert.Throws<IamException>(() => AccountAdministrationRules.Transition(AccountStatus.SUSPENDED, "reactivate", false));
        foreach (var reason in new[] { "", " ", "bad\nreason", new string('x', 501) })
            Assert.Throws<IamException>(() => AccountAdministrationRules.Reason(reason));
    }

    [Fact] public void Legacy_admin_lock_is_suspension_and_removed_actions_cannot_change_state()
    {
        Assert.Equal(AccountStatus.SUSPENDED, AccountStatus.LOCKED.Canonical());
        Assert.Equal(AccountStatus.ACTIVE, AccountAdministrationRules.Transition(AccountStatus.LOCKED, "reactivate", true));
        Assert.Equal(AccountStatus.DEACTIVATED, AccountAdministrationRules.Transition(AccountStatus.LOCKED, "deactivate", true));
        Assert.Equal(AccountStatus.DEACTIVATED, AccountAdministrationRules.Transition(AccountStatus.SUSPENDED, "deactivate", true));
        foreach (var status in Enum.GetValues<AccountStatus>())
            foreach (var removed in new[] { "lock", "unlock" })
                Assert.Equal("INVALID_ACCOUNT_STATE_TRANSITION", Assert.Throws<IamException>(
                    () => AccountAdministrationRules.Transition(status, removed, true)).Code);
        Assert.Throws<IamException>(() => AccountAdministrationRules.Transition(AccountStatus.LOCKED, "reactivate", false));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
    }

    [Fact] public void Failed_login_lockout_expires_and_success_clears_failures()
    {
        var options = new LoginSecurityOptions { MaxFailedAttempts = 2 };
        var login = new LoginSecurityPolicy(options); var state = new AccountSecurityState();
        var now = new FixedClock().GetUtcNow();
        Assert.False(login.Fail(state, now)); Assert.True(login.Fail(state, now)); Assert.True(login.IsLocked(state, now));
        Assert.False(login.IsLocked(state, now + options.LockoutDuration));
        Assert.False(login.Fail(state, now + options.LockoutDuration));
        login.Succeed(state, now); Assert.Equal(0, state.FailedLoginCount); Assert.Null(state.LockedUntil);
    }
}
