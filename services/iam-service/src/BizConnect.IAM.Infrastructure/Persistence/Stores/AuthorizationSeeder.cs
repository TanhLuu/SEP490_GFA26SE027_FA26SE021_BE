using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BizConnect.IAM.Infrastructure.Persistence.Stores;

public sealed class AuthorizationSeeder(IAMDbContext db, TimeProvider clock) : IAuthorizationSeeder
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await AuthorizationStore.LockAsync(db, ct);
            // Upgrade existing installations before checking canonical metadata. Preserve the permission ID,
            // but revoke all tenant/custom grants so an AA can never delegate platform feature control.
            var featureControl = await db.Permissions.SingleOrDefaultAsync(p => p.Code == "TENANT_FEATURE_CONFIGURE", ct);
            if (featureControl is not null)
            {
                var superAdminIds = db.Roles.Where(r => r.Code == "SUPER_ADMIN" && r.RoleType == RoleType.SYSTEM &&
                    r.OwnerScopeType == OwnerScopeType.PLATFORM && r.OwnerScopeId == null).Select(r => r.RoleId);
                db.RolePermissions.RemoveRange(await db.RolePermissions.Where(p => p.PermissionId == featureControl.PermissionId &&
                    !superAdminIds.Contains(p.RoleId)).ToListAsync(ct));
                db.PermissionScopes.RemoveRange(await db.PermissionScopes.Where(p => p.PermissionId == featureControl.PermissionId &&
                    p.ScopeType != ScopeType.PLATFORM).ToListAsync(ct));
                if (!await db.PermissionScopes.AnyAsync(p => p.PermissionId == featureControl.PermissionId && p.ScopeType == ScopeType.PLATFORM, ct))
                    db.PermissionScopes.Add(new PermissionScope { PermissionId = featureControl.PermissionId, ScopeType = ScopeType.PLATFORM });
                featureControl.IsCustomAssignable = false;
                await db.SaveChangesAsync(ct);
            }
            // Retire permissions for removed exports, AA-operated B2B flows and support cancellation.
            // Remove dependent mappings first; keep all other canonical consistency checks.
            var retired = await db.Permissions.Where(p =>
                p.Code == "TENANT_EXPORT_READ" || p.Code == "TENANT_EXPORT_REQUEST" ||
                p.Code == "B2B_OPPORTUNITY_MANAGE" || p.Code == "B2B_INTRODUCTION_MANAGE" ||
                p.Code == "TENANT_SUPPORT_CANCEL").ToListAsync(ct);
            if (retired.Count > 0)
            {
                var retiredIds = retired.Select(p => p.PermissionId).ToArray();
                db.RolePermissions.RemoveRange(await db.RolePermissions
                    .Where(p => retiredIds.Contains(p.PermissionId)).ToListAsync(ct));
                db.PermissionScopes.RemoveRange(await db.PermissionScopes
                    .Where(p => retiredIds.Contains(p.PermissionId)).ToListAsync(ct));
                db.Permissions.RemoveRange(retired);
                await db.SaveChangesAsync(ct);
            }
            var roles = await db.Roles.Where(r => r.RoleType == RoleType.SYSTEM || IamAuthorizationCatalog.SystemRoles.Contains(r.Code)).ToListAsync(ct);
            if (roles.Any(r => !IamAuthorizationCatalog.SystemRoles.Contains(r.Code) || r.RoleType != RoleType.SYSTEM || r.OwnerScopeType != OwnerScopeType.PLATFORM || r.OwnerScopeId != null) ||
                roles.GroupBy(r => r.Code).Any(g => g.Count() > 1)) throw new InvalidOperationException("Canonical IAM system roles are inconsistent.");
            var now = clock.GetUtcNow();
            foreach (var code in IamAuthorizationCatalog.SystemRoles)
            {
                var role = roles.SingleOrDefault(r => r.Code == code);
                if (role is null)
                {
                    role = new Role { RoleId = Guid.NewGuid(), Code = code, Name = code, RoleType = RoleType.SYSTEM,
                        OwnerScopeType = OwnerScopeType.PLATFORM, Status = RoleStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
                    db.Roles.Add(role); roles.Add(role);
                }
                else if (role.Status != RoleStatus.ACTIVE) throw new InvalidOperationException("Canonical IAM system role is inactive.");
            }
            var codes = IamAuthorizationCatalog.Permissions.Select(p => p.Code).ToArray();
            var permissions = await db.Permissions.Where(p => codes.Contains(p.Code)).ToListAsync(ct);
            var scopes = await db.PermissionScopes.ToListAsync(ct);
            foreach (var definition in IamAuthorizationCatalog.Permissions)
            {
                var permission = permissions.SingleOrDefault(p => p.Code == definition.Code);
                if (permission is null)
                {
                    permission = new Permission { PermissionId = Guid.NewGuid(), Code = definition.Code, Name = definition.Name, Description = definition.Description,
                        ServiceName = definition.Code.StartsWith("INSIGHTS_", StringComparison.Ordinal) ? "InsightsAudit" : definition.Code.StartsWith("B2B_", StringComparison.Ordinal) ? "B2BNetworking" : definition.Code.StartsWith("COMMUNITY_", StringComparison.Ordinal) ? "CommunityEvent" : definition.Code.StartsWith("TENANT_", StringComparison.Ordinal) ? "PlatformTenant" : "IAM", IsCustomAssignable = definition.CustomAssignable, Status = PermissionStatus.ACTIVE, CreatedAt = now };
                    db.Permissions.Add(permission); permissions.Add(permission);
                    foreach (var type in definition.Scopes) db.PermissionScopes.Add(new PermissionScope { PermissionId = permission.PermissionId, ScopeType = type });
                }
                else
                {
                    var actual = scopes.Where(s => s.PermissionId == permission.PermissionId).Select(s => s.ScopeType).ToHashSet();
                    if (permission.ServiceName != (definition.Code.StartsWith("INSIGHTS_", StringComparison.Ordinal) ? "InsightsAudit" : definition.Code.StartsWith("B2B_", StringComparison.Ordinal) ? "B2BNetworking" : definition.Code.StartsWith("COMMUNITY_", StringComparison.Ordinal) ? "CommunityEvent" : definition.Code.StartsWith("TENANT_", StringComparison.Ordinal) ? "PlatformTenant" : "IAM") || permission.IsCustomAssignable != definition.CustomAssignable || permission.Status != PermissionStatus.ACTIVE || !actual.SetEquals(definition.Scopes))
                        throw new InvalidOperationException("Canonical IAM permission metadata is inconsistent.");
                    // Display text follows the catalog so administrators always read the current wording.
                    if (permission.Name != definition.Name || permission.Description != definition.Description)
                    {
                        permission.Name = definition.Name;
                        permission.Description = definition.Description;
                    }
                }
            }
            var roleIds = roles.Select(r => r.RoleId).ToArray();
            var mappings = await db.RolePermissions.Where(rp => roleIds.Contains(rp.RoleId)).ToListAsync(ct);
            foreach (var role in roles)
            {
                // BUSINESS_OWNER keeps Company read authority, never Association staff-management permissions.
                var expected = permissions.Where(p => role.Code == "SUPER_ADMIN" ||
                    role.Code == "ASSOCIATION_ADMIN" && p.IsCustomAssignable ||
                    role.Code == "BUSINESS_OWNER" && p.Code is "iam.permissions.read" or "iam.roles.read" or "iam.role_assignments.read")
                    .Select(p => p.PermissionId).ToHashSet();
                if (mappings.Any(m => m.RoleId == role.RoleId && !expected.Contains(m.PermissionId))) throw new InvalidOperationException("Canonical IAM system-role permissions are inconsistent.");
                foreach (var permissionId in expected.Where(id => !mappings.Any(m => m.RoleId == role.RoleId && m.PermissionId == id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = role.RoleId, PermissionId = permissionId, GrantedAt = now });
            }
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        finally { db.ChangeTracker.Clear(); }
    }
}

public sealed class AuthorizationSeedStartup(IServiceScopeFactory scopes, IConfiguration configuration) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (!configuration.GetValue("AuthorizationSeed:Enabled", true)) return;
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAuthorizationSeeder>().SeedAsync(ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
