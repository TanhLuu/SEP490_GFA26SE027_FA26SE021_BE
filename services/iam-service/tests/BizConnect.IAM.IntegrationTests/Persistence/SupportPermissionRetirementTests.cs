using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Persistence;

public sealed class SupportPermissionRetirementTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Old_support_cancel_assignments_do_not_block_startup_or_survive_reseeding()
    {
        await using var db = fixture.CreateContext();
        var seeder = new AuthorizationSeeder(db, TimeProvider.System);
        await seeder.SeedAsync();
        var permission = new Permission {
            PermissionId = Guid.NewGuid(), Code = "TENANT_SUPPORT_CANCEL", Name = "Old support cancel",
            ServiceName = "PlatformTenant", IsCustomAssignable = true, Status = PermissionStatus.ACTIVE,
            CreatedAt = TestData.Now
        };
        var custom = TestData.Role();
        var admin = await db.Roles.SingleAsync(r => r.Code == "ASSOCIATION_ADMIN");
        db.Permissions.Add(permission); db.Roles.Add(custom);
        db.PermissionScopes.Add(new PermissionScope { PermissionId = permission.PermissionId, ScopeType = ScopeType.TENANT });
        foreach (var role in new[] { admin, custom })
            db.RolePermissions.Add(new RolePermission { RoleId = role.RoleId, PermissionId = permission.PermissionId, GrantedAt = TestData.Now });
        var read = await db.Permissions.SingleAsync(p => p.Code == "TENANT_SUPPORT_READ");
        db.RolePermissions.Add(new RolePermission { RoleId = custom.RoleId, PermissionId = read.PermissionId, GrantedAt = TestData.Now });
        await db.SaveChangesAsync();

        await seeder.SeedAsync();
        await seeder.SeedAsync();
        Assert.False(await db.Permissions.AnyAsync(p => p.Code == "TENANT_SUPPORT_CANCEL"));
        Assert.False(await db.RolePermissions.AnyAsync(p => p.PermissionId == permission.PermissionId));
        Assert.False(await db.PermissionScopes.AnyAsync(p => p.PermissionId == permission.PermissionId));
        Assert.True(await db.RolePermissions.AnyAsync(p => p.RoleId == custom.RoleId && p.PermissionId == read.PermissionId));
        Assert.True(await db.Roles.AnyAsync(r => r.RoleId == custom.RoleId && r.Name == custom.Name));
    }
}
