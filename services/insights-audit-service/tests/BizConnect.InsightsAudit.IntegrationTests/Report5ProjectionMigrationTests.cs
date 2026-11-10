using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests;

public sealed class Report5ProjectionMigrationTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    [Fact(DisplayName = "IT-INSIGHTS-009: Removing the retired projection drops its table; rollback restores an empty table with constraints and forced tenant RLS")]
    public async Task Retired_projection_rollback_restores_empty_schema_and_row_security()
    {
        await using var db = fixture.Open();
        var migrations = db.GetService<IMigrationsAssembly>();
        var latest = migrations.Migrations.Last();
        var migration = migrations.CreateMigration(latest.Value, db.Database.ProviderName!);
        var table = Assert.Single(migration.UpOperations.OfType<DropTableOperation>()).Name;
        var migrator = db.GetService<IMigrator>();
        var previous = migrations.Migrations.Keys.Reverse().Skip(1).First();
        Assert.False(await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS(SELECT 1 FROM information_schema.tables
                WHERE table_schema = 'public' AND table_name = {table}) AS "Value"
            """).SingleAsync());

        await migrator.MigrateAsync(previous);
        try
        {
            var columns = await db.Database.SqlQuery<string>($"""
                SELECT column_name || ':' || udt_name || ':' || is_nullable AS "Value"
                FROM information_schema.columns WHERE table_schema = 'public' AND table_name = {table}
                ORDER BY column_name
                """).ToArrayAsync();
            Assert.Equal(new[] { "company_id:uuid:NO", "context_json:jsonb:YES", "engagement_risk_projection_id:uuid:NO",
                "membership_id:uuid:YES", "source_calculated_at:timestamptz:NO", "tenant_id:uuid:NO" }, columns);
            Assert.Equal(0L, await fixture.Scalar($"SELECT count(*) FROM {new NpgsqlCommandBuilder().QuoteIdentifier(table)}"));
            Assert.True(await db.Database.SqlQuery<bool>($"""
                SELECT c.relrowsecurity AND c.relforcerowsecurity
                    AND EXISTS(SELECT 1 FROM pg_policies p WHERE p.schemaname = 'public' AND p.tablename = {table}
                        AND p.policyname = 'bizconnect_tenant_isolation' AND p.qual = p.with_check
                        AND p.qual LIKE '%app.tenant_scope%' AND p.qual LIKE '%app.tenant_id%')
                    AND EXISTS(SELECT 1 FROM pg_constraint k WHERE k.conrelid = c.oid AND k.contype = 'p')
                    AND EXISTS(SELECT 1 FROM pg_constraint k WHERE k.conrelid = c.oid AND k.conname = 'ck_engagement_context')
                    AND EXISTS(SELECT 1 FROM pg_indexes i WHERE i.schemaname = 'public' AND i.tablename = {table}
                        AND i.indexdef LIKE '%UNIQUE%tenant_id, company_id%') AS "Value"
                FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'public' AND c.relname = {table}
                """).SingleAsync());
        }
        finally
        {
            await migrator.MigrateAsync();
        }
        Assert.False(await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS(SELECT 1 FROM information_schema.tables
                WHERE table_schema = 'public' AND table_name = {table}) AS "Value"
            """).SingleAsync());
    }
}
