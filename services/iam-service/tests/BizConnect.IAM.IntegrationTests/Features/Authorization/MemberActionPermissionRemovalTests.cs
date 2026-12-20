using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.Infrastructure.Persistence.Migrations;
using BizConnect.IAM.IntegrationTests.Common;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Features.Authorization;

/// <summary>Databases seeded before the release that dropped the member-action permissions still hold them, granted to the
/// system roles and to custom roles. The migration must remove them, or the seeder stops IAM on start.</summary>
public sealed class MemberActionPermissionRemovalTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly string[] Removed = ["COMMUNITY_VOTING_CAST", "COMMUNITY_SURVEY_RESPOND", "COMMUNITY_EVENT_REGISTER"];

    private async Task SeedAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAuthorizationSeeder>().SeedAsync();
    }

    /// <summary>The state an older release left: the three permissions with their scope, granted to every system role
    /// that takes all assignable permissions, and to one association's custom role next to a permission that stays.</summary>
    private async Task<Role> SeedLegacyGrantsAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var admins = await db.Roles.Where(r => r.Code == "ASSOCIATION_ADMIN" || r.Code == "SUPER_ADMIN").ToListAsync();
        var kept = await db.Permissions.SingleAsync(p => p.Code == "COMMUNITY_VOTING_READ");
        var custom = new Role { RoleId = Guid.NewGuid(), Code = "STAFF_" + Guid.NewGuid().ToString("N")[..8], Name = "Nhân sự biểu quyết",
            RoleType = RoleType.CUSTOM, OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = Guid.NewGuid(), Status = RoleStatus.ACTIVE,
            CreatedAt = now, UpdatedAt = now };
        db.Roles.Add(custom);
        db.RolePermissions.Add(new RolePermission { RoleId = custom.RoleId, PermissionId = kept.PermissionId, GrantedAt = now });
        foreach (var code in Removed)
        {
            var permission = new Permission { PermissionId = Guid.NewGuid(), Code = code, Name = code, Description = code, ServiceName = "CommunityEvent",
                IsCustomAssignable = true, Status = PermissionStatus.ACTIVE, CreatedAt = now };
            db.Permissions.Add(permission);
            db.PermissionScopes.Add(new PermissionScope { PermissionId = permission.PermissionId, ScopeType = ScopeType.TENANT });
            foreach (var role in admins.Append(custom))
                db.RolePermissions.Add(new RolePermission { RoleId = role.RoleId, PermissionId = permission.PermissionId, GrantedAt = now });
        }
        await db.SaveChangesAsync();
        return custom;
    }

    private async Task MigrateAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        var removal = new RemoveMemberActionPermissions().UpOperations.OfType<SqlOperation>().Single();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = removal.Sql;
        await command.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task OldGrantsStopTheSeeder_TheMigrationRemovesThemAndKeepsEverythingElse()
    {
        await SeedAsync();
        var custom = await SeedLegacyGrantsAsync();

        // Without the migration the new catalog finds system roles holding unknown permissions and IAM does not start.
        await Assert.ThrowsAsync<InvalidOperationException>(SeedAsync);

        await MigrateAsync();
        await SeedAsync();

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        Assert.False(await db.Permissions.AnyAsync(p => Removed.Contains(p.Code)));
        var role = await db.Roles.AsNoTracking().SingleAsync(r => r.RoleId == custom.RoleId);
        Assert.Equal(custom.Version + 1, role.Version);
        var remaining = await (from rp in db.RolePermissions join p in db.Permissions on rp.PermissionId equals p.PermissionId
            where rp.RoleId == custom.RoleId select p.Code).ToListAsync();
        Assert.Equal(["COMMUNITY_VOTING_READ"], remaining);
        var admin = await db.Roles.SingleAsync(r => r.Code == "ASSOCIATION_ADMIN");
        Assert.True(await db.RolePermissions.AnyAsync(rp => rp.RoleId == admin.RoleId));
    }

    [Fact]
    public async Task MigrationOnADatabaseWithoutThePermissions_ChangesNothing()
    {
        await SeedAsync();
        int Count(IAMDbContext db) => db.RolePermissions.Count();
        int before;
        using (var scope = Factory.Services.CreateScope())
            before = Count(scope.ServiceProvider.GetRequiredService<IAMDbContext>());

        await MigrateAsync();
        await SeedAsync();

        using var after = Factory.Services.CreateScope();
        Assert.Equal(before, Count(after.ServiceProvider.GetRequiredService<IAMDbContext>()));
    }
}
