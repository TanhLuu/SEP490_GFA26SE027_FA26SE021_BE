using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class StaffDelegationValidationTests
{
    private sealed class Authorization : IScopedAuthorizationService
    {
        public HashSet<string> Owned { get; } = ["iam.role_assignments.manage", "COMMUNITY_EVENT_READ"];
        public string DenialReason { get; set; } = "PERMISSION_DENIED";
        public List<(Guid Session, string Permission, Scope Scope)> Calls { get; } = [];
        public Task<AuthorizationDecision> AuthorizeAsync(Guid account, Guid session, string permission, Scope scope, CancellationToken ct = default)
        {
            Calls.Add((session, permission, scope));
            return Task.FromResult(new AuthorizationDecision(Owned.Contains(permission), DenialReason));
        }
        public Task<EffectivePermissions> EffectiveAsync(Guid account, Guid session, Scope scope, CancellationToken ct = default)
            => throw new InvalidOperationException("Delegation must use live authorization.");
    }

    private sealed class Scenario
    {
        public Guid Actor { get; } = Guid.NewGuid();
        public Guid Session { get; } = Guid.NewGuid();
        public Scope Target { get; } = new(ScopeType.TENANT, Guid.NewGuid());
        public Role Role { get; }
        public PermissionView Permission { get; set; } = new("COMMUNITY_EVENT_READ", "Read events", null,
            "community-event-service", true, [ScopeType.TENANT], "ACTIVE");
        public Authorization Access { get; } = new();
        public StaffDelegationValidator Validator { get; }

        public Scenario()
        {
            Role = new() { RoleId = Guid.NewGuid(), Code = "EVENT_READER", Name = "Event reader", RoleType = RoleType.CUSTOM, OwnerScopeType = OwnerScopeType.TENANT,
                OwnerScopeId = Target.Id, Status = RoleStatus.ACTIVE };
            var admin = new Role { RoleId = Guid.NewGuid(), Code = "ASSOCIATION_ADMIN", Name = "Administrator", RoleType = RoleType.SYSTEM,
                OwnerScopeType = OwnerScopeType.PLATFORM, Status = RoleStatus.ACTIVE };
            var assignment = new AccountRoleAssignment { AccountId = Actor, RoleId = admin.RoleId,
                TargetScopeType = ScopeType.TENANT, TargetScopeId = Target.Id, Status = RoleAssignmentStatus.ACTIVE,
                EffectiveFrom = DateTimeOffset.UtcNow.AddMinutes(-1) };
            var manage = new Permission { Code = "iam.role_assignments.manage", Name = "Manage assignments", ServiceName = "iam-service", Status = PermissionStatus.ACTIVE };
            var store = InitialPasswordTests.Port.Create<IAuthorizationStore>((method, args) => method.Name switch
            {
                "PathsAsync" => Task.FromResult<IReadOnlyList<AuthorizationPath>>([new(assignment, admin, manage, [ScopeType.TENANT])]),
                "RoleAsync" => Task.FromResult<Role?>((Guid)args[0]! == Role.RoleId ? Role : null),
                "RolePermissionsAsync" => Task.FromResult<IReadOnlyList<PermissionView>>([Permission]),
                _ => throw new InvalidOperationException("Delegation cannot write or access unrelated persistence: " + method.Name)
            });
            Validator = new(store, Access, new ScopeRules(), TimeProvider.System);
        }
        public Task<Role> Validate() => Validator.ValidateAsync(Actor, Session, Role.RoleId, Target, default);
    }

    [Fact]
    public async Task Every_custom_permission_requires_the_current_session_and_own_tenant_authority()
    {
        var s = new Scenario();
        Assert.Same(s.Role, await s.Validate());
        Assert.Contains(s.Access.Calls, call => call.Permission == "COMMUNITY_EVENT_READ");
        Assert.All(s.Access.Calls, call => Assert.Equal((s.Session, s.Target), (call.Session, call.Scope)));
        s.Access.Owned.Remove("COMMUNITY_EVENT_READ");
        Assert.Equal("FORBIDDEN", (await Assert.ThrowsAsync<IamException>(s.Validate)).Code);
    }

    [Fact]
    public async Task Empty_sessions_and_MFA_denials_cannot_grant_staff_authority()
    {
        var s = new Scenario();
        Assert.Equal("UNAUTHORIZED", (await Assert.ThrowsAsync<IamException>(() =>
            s.Validator.ValidateAsync(s.Actor, Guid.Empty, s.Role.RoleId, s.Target, default))).Code);
        Assert.Empty(s.Access.Calls);
        s.Access.Owned.Clear(); s.Access.DenialReason = "MFA_REQUIRED";
        Assert.Equal("MFA_REQUIRED", (await Assert.ThrowsAsync<IamException>(s.Validate)).Code);
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("not-delegable")]
    [InlineData("wrong-scope")]
    [InlineData("definition-write")]
    public async Task Invalid_custom_permission_mappings_are_rejected(string state)
    {
        var s = new Scenario();
        s.Permission = state switch
        {
            "inactive" => s.Permission with { Status = "INACTIVE" },
            "not-delegable" => s.Permission with { IsCustomAssignable = false },
            "wrong-scope" => s.Permission with { AllowedScopes = [ScopeType.COMPANY] },
            _ => s.Permission with { Code = "iam.roles.manage" }
        };
        Assert.Equal("PERMISSION_NOT_ASSIGNABLE", (await Assert.ThrowsAsync<IamException>(s.Validate)).Code);
    }

    [Fact]
    public async Task Inactive_system_and_foreign_roles_cannot_be_used_for_staff_creation()
    {
        var s = new Scenario();
        s.Role.Status = RoleStatus.INACTIVE;
        Assert.Equal("STAFF_ROLE_INVALID", (await Assert.ThrowsAsync<IamException>(s.Validate)).Code);
        s.Role.Status = RoleStatus.ACTIVE; s.Role.RoleType = RoleType.SYSTEM;
        Assert.Equal("STAFF_ROLE_INVALID", (await Assert.ThrowsAsync<IamException>(s.Validate)).Code);
        s.Role.RoleType = RoleType.CUSTOM; s.Role.OwnerScopeId = Guid.NewGuid();
        Assert.Equal("INVALID_ASSIGNMENT_SCOPE", (await Assert.ThrowsAsync<IamException>(s.Validate)).Code);
    }
}
