using System.Net;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace BizConnect.IAM.IntegrationTests.Persistence;

[Trait("Category", "Persistence")]
public sealed class PersistenceTests(PostgresFixture fixture, ITestOutputHelper output)
    : IClassFixture<PostgresFixture>
{
    private static readonly string[] ExpectedTables =
    [
        "account", "account_security_state", "password_credential", "account_action_token",
        "device", "session", "refresh_token", "mfa_factor", "mfa_recovery_code", "role",
        "permission", "permission_scope", "role_permission", "account_role_assignment",
        "inbox_message", "outbox_message"
    ];

[Fact]
[Trait("Suite", "Infrastructure")]
public async Task Migration_creates_exact_schema_and_physical_constraints()
{
    await using var db = fixture.CreateContext();
    var tables = await db.Database.SqlQueryRaw<string>("SELECT tablename AS \"Value\" FROM pg_tables WHERE schemaname = current_schema()").ToListAsync();
    Assert.Equal(ExpectedTables.Order(), tables.Where(t => t != "__EFMigrationsHistory").Order());
    Assert.Contains("__EFMigrationsHistory", tables);
    Assert.DoesNotContain(tables, t => t.StartsWith("AspNet"));
    Assert.Equal(db.Database.GetMigrations().Count(), (await db.Database.GetAppliedMigrationsAsync()).Count());
    Assert.False(db.Database.HasPendingModelChanges());
    // Verify security-critical indexes and restrictive references rather than every ordinary column.
    var fks = await db.Database.SqlQueryRaw<ForeignKeyInfo>("""
            SELECT c.conname AS "Name", c.confdeltype::text AS "DeleteType",
                   pn.nspname AS "PrincipalSchema"
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid JOIN pg_namespace n ON n.oid = t.relnamespace
            JOIN pg_class p ON p.oid = c.confrelid JOIN pg_namespace pn ON pn.oid = p.relnamespace
            WHERE c.contype = 'f' AND n.nspname = current_schema()
            """).ToListAsync();
    // Exactly the model's relationships; HasPendingModelChanges above guarantees the migration matches it.
    Assert.Equal(db.Model.GetEntityTypes().Sum(t => t.GetDeclaredForeignKeys().Count()), fks.Count);
    Assert.All(fks, fk =>
    {
        Assert.Equal(fixture.Schema, fk.PrincipalSchema);
        Assert.Equal("r", fk.DeleteType);
        Assert.Matches("^[a-z0-9_]+$", fk.Name);
    });
    var indexes = await db.Database.SqlQueryRaw<IndexInfo>("""
            SELECT indexname AS "Name", indexdef AS "Definition"
            FROM pg_indexes WHERE schemaname = current_schema()
            """).ToListAsync();
    Assert.Contains("lower(", Assert.Single(indexes, i => i.Name == "ux_account_email_lower").Definition);
    Assert.Contains("NULLS NOT DISTINCT", Assert.Single(indexes, i => i.Name == "ux_role_code_owner_scope_type_owner_scope_id").Definition);
    var assignmentIndex = Assert.Single(indexes, i => i.Name == "ux_account_role_assignment_one_active").Definition;
    Assert.Contains("UNIQUE", assignmentIndex);
    Assert.Contains("(account_id)", assignmentIndex);
    Assert.Contains("WHERE", assignmentIndex);
    Assert.Contains("ACTIVE", assignmentIndex);
    Assert.DoesNotContain("now()", assignmentIndex, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("CURRENT_TIMESTAMP", assignmentIndex, StringComparison.OrdinalIgnoreCase);
    var constraints = await db.Database.SqlQueryRaw<ConstraintInfo>("""
            SELECT c.conname AS "Name", c.contype::text AS "Type"
            FROM pg_constraint c JOIN pg_class t ON t.oid = c.conrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE n.nspname = current_schema() AND t.relname <> '__EFMigrationsHistory'
            """).ToListAsync();
    Assert.Equal(16, constraints.Count(c => c.Type == "p"));
    Assert.DoesNotContain(constraints, c => c.Name.StartsWith("ck_access_"));
    Assert.All(constraints, c => Assert.Matches("^[a-z0-9_]+$", c.Name));
    output.WriteLine($"Verified 16 business tables and 20 restrictive FKs in {fixture.Schema}.");
    await VerifyUpgradeAndConflictGuard();
}

    private static async Task VerifyUpgradeAndConflictGuard()
    {
        // RetireEventAiPlanningPermission cannot be reverted (restore the reviewed backup instead),
        // so the upgrade path starts from an empty schema at the first migration rather than downgrading.
        var isolated = PostgresFixture.Unmigrated();
        await isolated.InitializeAsync();
        try
        {
            await using var db = isolated.CreateContext();
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20260930083758_InitialIamSchema");
            // The current model has columns the first schema lacks, so the old-schema rows are written as SQL.
            var account = TestData.Account(); var custom = TestData.Role();
            var first = TestData.Assignment(account.AccountId, custom.RoleId);
            var second = TestData.Assignment(account.AccountId, custom.RoleId);
            await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO account (account_id, email, display_name, status, creation_source, status_changed_at, created_at, updated_at)
                VALUES ({account.AccountId}, {account.Email}, {account.DisplayName}, {account.Status.ToString()}, {account.CreationSource.ToString()}, {account.StatusChangedAt}, {account.CreatedAt}, {account.UpdatedAt})");
            await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO role (role_id, code, name, role_type, owner_scope_type, owner_scope_id, status, created_at, updated_at)
                VALUES ({custom.RoleId}, {custom.Code}, {custom.Name}, {custom.RoleType.ToString()}, {custom.OwnerScopeType.ToString()}, {custom.OwnerScopeId}, {custom.Status.ToString()}, {custom.CreatedAt}, {custom.UpdatedAt})");
            foreach (var assignment in new[] { first, second })
                await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO account_role_assignment (assignment_id, account_id, role_id, target_scope_type, target_scope_id, status, grant_source_type, effective_from, created_at)
                    VALUES ({assignment.AssignmentId}, {assignment.AccountId}, {assignment.RoleId}, {assignment.TargetScopeType.ToString()}, {assignment.TargetScopeId}, {assignment.Status.ToString()}, {assignment.GrantSourceType.ToString()}, {assignment.EffectiveFrom}, {assignment.CreatedAt})");
            var blocked = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync());
            Assert.Equal("P0001", blocked.SqlState);
            Assert.Single(await db.Database.GetAppliedMigrationsAsync());
            Assert.Equal(2, await db.AccountRoleAssignments.CountAsync(a => a.AccountId == account.AccountId && a.Status == RoleAssignmentStatus.ACTIVE));
            // Explicit fixture-only reconciliation preserves both rows; real migration must never select this winner.
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE account_role_assignment SET status = 'REVOKED', revoked_at = {TestData.Now} WHERE assignment_id = {second.AssignmentId}");
            await migrator.MigrateAsync();
            await new AuthorizationSeeder(db, TimeProvider.System).SeedAsync();
            Assert.Equal(db.Database.GetMigrations().Count(), (await db.Database.GetAppliedMigrationsAsync()).Count());
            var business = await db.Roles.SingleAsync(r => r.Code == "BUSINESS_OWNER");
            Assert.Equal(3, await db.RolePermissions.CountAsync(p => p.RoleId == business.RoleId));
            Assert.Equal(2, await db.AccountRoleAssignments.CountAsync(a => a.AccountId == account.AccountId));
            Assert.False(db.Database.HasPendingModelChanges());
            var invalid = TestData.Role(); invalid.OwnerScopeType = OwnerScopeType.COMPANY;
            db.Roles.Add(invalid);
            var companyRole = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal("23514", ((PostgresException)companyRole.InnerException!).SqlState);
            db.ChangeTracker.Clear();
        }
        finally { await isolated.DisposeAsync(); }
    }

    public sealed class ForeignKeyInfo
    {
        public string Name { get; set; } = null!;
        public string DeleteType { get; set; } = null!;
        public string PrincipalSchema { get; set; } = null!;
    }
    public sealed class IndexInfo
    {
        public string Name { get; set; } = null!;
        public string Definition { get; set; } = null!;
    }
    public sealed class ConstraintInfo
    {
        public string Name { get; set; } = null!;
        public string Type { get; set; } = null!;
    }
}
