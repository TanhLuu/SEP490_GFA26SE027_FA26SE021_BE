using BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;
using Npgsql;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class PlanFeatureMigrationTests
{
    [PostgreSqlFact]
    public async Task GroupedBenefits_BackfillIsIdempotent_AndPreservesExistingTermsAndMappings()
    {
        using var database = new PostgreSqlTestDatabase("0");
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(); await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE feature_definitions (feature_id TEXT PRIMARY KEY, code TEXT UNIQUE NOT NULL, name TEXT NOT NULL, description TEXT, status TEXT NOT NULL);
            CREATE TABLE plan_versions (plan_version_id TEXT PRIMARY KEY, price_amount NUMERIC NOT NULL, billing_period TEXT NOT NULL);
            CREATE TABLE plan_version_features (plan_version_id TEXT NOT NULL, feature_id TEXT NOT NULL, PRIMARY KEY(plan_version_id, feature_id));
            INSERT INTO feature_definitions VALUES ('existing-ai', 'AI_ACCESS', 'AI', null, 'ACTIVE');
            INSERT INTO plan_versions VALUES ('year', 120000, 'YEARLY'), ('month', 20000, 'MONTHLY');
            INSERT INTO plan_version_features VALUES ('year', 'existing-ai');
            """;
        await command.ExecuteNonQueryAsync();
        command.CommandText = Assert.Single(new PreserveExistingGroupedPackageAccess().UpOperations.OfType<SqlOperation>()).Sql;
        await command.ExecuteNonQueryAsync(); await command.ExecuteNonQueryAsync();
        command.CommandText = "SELECT COUNT(*) FROM plan_version_features";
        Assert.Equal(9L, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT COUNT(*) FROM feature_definitions";
        Assert.Equal(5L, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT price_amount || ':' || billing_period FROM plan_versions WHERE plan_version_id='year'";
        Assert.Equal("120000:YEARLY", await command.ExecuteScalarAsync());
        command.CommandText = "SELECT COUNT(*) FROM plan_version_features WHERE feature_id='existing-ai'";
        Assert.Equal(1L, await command.ExecuteScalarAsync());
    }

    [PostgreSqlFact]
    public async Task RemovingIncludedFlag_PreservesGrantedMappingsAndNeverGrantsExcludedMappings()
    {
        // Exercise legacy-data conversion only inside the fixture's isolated test schema.
        using var database = new PostgreSqlTestDatabase("0");
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE plan_version_features (plan_version_id TEXT NOT NULL, feature_id TEXT NOT NULL, is_enabled BOOLEAN NOT NULL, PRIMARY KEY(plan_version_id, feature_id));
            INSERT INTO plan_version_features VALUES ('plan-a', 'enabled', TRUE), ('plan-a', 'excluded', FALSE), ('plan-b', 'enabled', TRUE);
            """;
        await command.ExecuteNonQueryAsync();
        var migration = new RemovePlanFeatureIncludedFlag();
        var cleanup = Assert.Single(migration.UpOperations.OfType<SqlOperation>(), x => x.Sql.StartsWith("DELETE"));
        var drop = Assert.Single(migration.UpOperations.OfType<DropColumnOperation>());
        Assert.Equal("plan_version_features", drop.Table); Assert.Equal("is_enabled", drop.Name);
        Assert.True(migration.UpOperations.ToList().IndexOf(cleanup) < migration.UpOperations.ToList().IndexOf(drop));
        command.CommandText = cleanup.Sql;
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
        command.CommandText = $"ALTER TABLE {drop.Table} DROP COLUMN {drop.Name};";
        await command.ExecuteNonQueryAsync();
        command.CommandText = "SELECT plan_version_id, feature_id FROM plan_version_features ORDER BY plan_version_id";
        await using (var reader = await command.ExecuteReaderAsync())
        {
            Assert.True(await reader.ReadAsync()); Assert.Equal("plan-a", reader.GetString(0)); Assert.Equal("enabled", reader.GetString(1));
            Assert.True(await reader.ReadAsync()); Assert.Equal("plan-b", reader.GetString(0)); Assert.Equal("enabled", reader.GetString(1));
            Assert.False(await reader.ReadAsync());
        }
        // Reverting the schema must preserve permissions of the retained mappings.
        Assert.Equal(true, Assert.Single(migration.DownOperations.OfType<AddColumnOperation>()).DefaultValue);
    }
}
