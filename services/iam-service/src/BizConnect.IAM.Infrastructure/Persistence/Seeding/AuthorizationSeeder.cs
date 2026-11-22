using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BizConnect.IAM.Infrastructure.Persistence.Seeding;

public sealed class AuthorizationSeeder(IAMDbContext db, TimeProvider clock) : IAuthorizationSeeder
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await AuthorizationStore.LockAsync(db, ct);
            // Reconciled on every start, unlike the one-time catalogs administrators edit: system roles and permissions
            // are decided by code, so a new release must add its permissions and wording to databases seeded before it.
            var roles = await db.Roles.Where(r => r.RoleType == RoleType.SYSTEM || IamAuthorizationCatalog.SystemRoles.Contains(r.Code)).ToListAsync(ct);
            if (roles.Any(r => !IamAuthorizationCatalog.SystemRoles.Contains(r.Code) || r.RoleType != RoleType.SYSTEM || r.OwnerScopeType != OwnerScopeType.PLATFORM || r.OwnerScopeId != null) ||
                roles.GroupBy(r => r.Code).Any(g => g.Count() > 1)) throw new InvalidOperationException("Canonical IAM system roles are inconsistent.");
            var now = clock.GetUtcNow();
            foreach (var definition in IamAuthorizationCatalog.SystemRoleDefinitions)
            {
                var role = roles.SingleOrDefault(r => r.Code == definition.Code);
                if (role is null)
                {
                    role = new Role { RoleId = Guid.NewGuid(), Code = definition.Code, Name = definition.Name, Description = definition.Description,
                        RoleType = RoleType.SYSTEM, OwnerScopeType = OwnerScopeType.PLATFORM, Status = RoleStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
                    db.Roles.Add(role); roles.Add(role);
                }
                else if (role.Status != RoleStatus.ACTIVE) throw new InvalidOperationException("Canonical IAM system role is inactive.");
                // SYSTEM roles cannot be edited, so their wording follows the catalog (also for roles seeded before it had one).
                else if (role.Name != definition.Name || role.Description != definition.Description)
                {
                    role.Name = definition.Name;
                    role.Description = definition.Description;
                    role.UpdatedAt = now;
                    role.Version++;
                }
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
                // BUSINESS_OWNER has only the Company app access permission: there are no Company staff roles, so the
                // staff-management reads it once carried are not part of what a business can do.
                var expected = permissions.Where(p => p.Code == IamAuthorizationCatalog.CompanyAppAccess
                        ? role.Code == "BUSINESS_OWNER"
                        : role.Code == "SUPER_ADMIN" || role.Code == "ASSOCIATION_ADMIN" && p.IsCustomAssignable)
                    .Select(p => p.PermissionId).ToHashSet();
                var unexpected = mappings.Where(m => m.RoleId == role.RoleId && !expected.Contains(m.PermissionId)).ToList();
                if (role.Code == "BUSINESS_OWNER") db.RolePermissions.RemoveRange(unexpected); // the three legacy staff reads
                else if (unexpected.Count > 0) throw new InvalidOperationException("Canonical IAM system-role permissions are inconsistent.");
                foreach (var permissionId in expected.Where(id => !mappings.Any(m => m.RoleId == role.RoleId && m.PermissionId == id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = role.RoleId, PermissionId = permissionId, GrantedAt = now });
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        finally { db.ChangeTracker.Clear(); }
    }
}

public sealed class AuthorizationSeedStartup(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAuthorizationSeeder>().SeedAsync(ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
