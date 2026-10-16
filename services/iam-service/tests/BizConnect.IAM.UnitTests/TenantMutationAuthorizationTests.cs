using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Xunit;
namespace BizConnect.IAM.UnitTests;
public sealed class TenantMutationAuthorizationTests
{
    [Theory]
    [InlineData("iam.roles.read", "TENANT_NOT_ACTIVE", true)]
    [InlineData("iam.roles.manage", "TENANT_NOT_ACTIVE", false)]
    [InlineData("iam.roles.manage", "TENANT_STATUS_UNAVAILABLE", false)]
    [InlineData("iam.roles.manage", null, true)]
    public async Task Suspended_scope_keeps_read_access_and_grants_but_denies_business_writes(string permission, string? denial, bool allowed)
    {
        var account = Guid.NewGuid(); var tenant = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        var session = new Session { AccountId = account, SessionId = Guid.NewGuid(), MfaVerifiedAt = now.AddSeconds(-1),
            IdleExpiresAt = now.AddHours(1), AbsoluteExpiresAt = now.AddHours(2) };
        var role = new Role { RoleId = Guid.NewGuid(), Code = "ASSOCIATION_ADMIN", Name = "AA", RoleType = RoleType.SYSTEM,
            OwnerScopeType = OwnerScopeType.PLATFORM, Status = RoleStatus.ACTIVE };
        var path = new AuthorizationPath(new AccountRoleAssignment { AccountId = account, RoleId = role.RoleId,
            TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant, Status = RoleAssignmentStatus.ACTIVE, EffectiveFrom = now.AddDays(-1) },
            role, new Permission { Code = permission, Name = permission, ServiceName = "iam", Status = PermissionStatus.ACTIVE }, [ScopeType.TENANT]);
        var store = InitialPasswordTests.Port.Create<IAuthorizationStore>((m, _) => m.Name switch {
            "SubjectAsync" => Task.FromResult(new AuthorizationSubject(true, session)),
            "PathsAsync" => Task.FromResult<IReadOnlyList<AuthorizationPath>>([path]),
            _ => throw new InvalidOperationException("Unexpected dependency")
        });
        var mfa = InitialPasswordTests.Port.Create<IMfaRequirementEvaluator>((_, _) => Task.FromResult(new MfaDecision(MfaRequirement.None, false)));
        var gate = InitialPasswordTests.Port.Create<ITenantMutationGate>((_, args) => {
            Assert.Equal(tenant, args[0]); return Task.FromResult(denial);
        });
        var service = new ScopedAuthorizationService(store, new ScopeRules(), TimeProvider.System, mfa, gate);
        var decision = await service.AuthorizeAsync(account, session.SessionId, permission, new(ScopeType.TENANT, tenant));
        Assert.Equal(allowed, decision.Allowed);
        Assert.Contains(permission, (await service.EffectiveAsync(account, session.SessionId, new(ScopeType.TENANT, tenant))).Permissions);
        Assert.Null(path.Assignment.RevokedAt);
    }
}
