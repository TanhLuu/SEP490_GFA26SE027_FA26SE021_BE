using BizConnect.IAM.Infrastructure.Persistence.Seeding;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence.Migrations;
using BizConnect.IAM.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace BizConnect.IAM.IntegrationTests;

// Feature 2 "Feature permission governance" of the Test Report.
public sealed class FeaturePermissionTests(IamDatabase fixture) : IClassFixture<IamDatabase>
{
    [Fact(DisplayName = "IT-IAM-004: Feature control permission becomes PLATFORM-only for SA; unrelated grants stay; reseeding changes nothing")]
    public async Task IT_IAM_004_UpgradeAndSeederRestrictFeatureControlToPlatform()
    {
        await using var db = fixture.Open();
        var seeder = new AuthorizationSeeder(db, TimeProvider.System);
        await seeder.SeedAsync();
        var permission = await db.Permissions.SingleAsync(p => p.Code == "TENANT_FEATURE_CONFIGURE");
        var reader = await db.Permissions.SingleAsync(p => p.Code == "TENANT_FEATURE_READ");
        var aa = await db.Roles.SingleAsync(r => r.Code == "ASSOCIATION_ADMIN");
        var sa = await db.Roles.SingleAsync(r => r.Code == "SUPER_ADMIN");
        var custom = new Role { RoleId = Guid.NewGuid(), Code = "FEATURE_OPERATOR", Name = "Feature operator", RoleType = RoleType.CUSTOM,
            OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = Guid.NewGuid(), Status = RoleStatus.ACTIVE,
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        db.Roles.Add(custom);
        db.RolePermissions.Add(new() { RoleId = custom.RoleId, PermissionId = reader.PermissionId, GrantedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();

        async Task RestoreLegacyState()
        {
            db.ChangeTracker.Clear();
            var control = await db.Permissions.SingleAsync(p => p.PermissionId == permission.PermissionId);
            control.IsCustomAssignable = true;
            db.PermissionScopes.RemoveRange(await db.PermissionScopes.Where(p => p.PermissionId == permission.PermissionId).ToArrayAsync());
            db.PermissionScopes.Add(new() { PermissionId = permission.PermissionId, ScopeType = ScopeType.TENANT });
            db.RolePermissions.AddRange(new RolePermission { RoleId = aa.RoleId, PermissionId = permission.PermissionId, GrantedAt = DateTimeOffset.UtcNow },
                new RolePermission { RoleId = custom.RoleId, PermissionId = permission.PermissionId, GrantedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }

        async Task AssertPlatformOnly()
        {
            db.ChangeTracker.Clear();
            Assert.False((await db.Permissions.SingleAsync(p => p.PermissionId == permission.PermissionId)).IsCustomAssignable);
            Assert.Equal(ScopeType.PLATFORM, Assert.Single(await db.PermissionScopes.Where(p => p.PermissionId == permission.PermissionId).ToArrayAsync()).ScopeType);
            Assert.Equal(sa.RoleId, Assert.Single(await db.RolePermissions.Where(p => p.PermissionId == permission.PermissionId).ToArrayAsync()).RoleId);
            Assert.True(await db.RolePermissions.AnyAsync(p => p.RoleId == custom.RoleId && p.PermissionId == reader.PermissionId));
        }

        await RestoreLegacyState();
        var migration = new RestrictTenantFeatureConfigurationToPlatform();
        var commands = db.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations);
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            foreach (var command in commands) await db.Database.ExecuteSqlRawAsync(command.CommandText);
            await transaction.CommitAsync();
        }
        await AssertPlatformOnly();
        // The seeder only verifies the migrated state; replaying it changes nothing.
        await seeder.SeedAsync();
        await seeder.SeedAsync();
        await AssertPlatformOnly();
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
