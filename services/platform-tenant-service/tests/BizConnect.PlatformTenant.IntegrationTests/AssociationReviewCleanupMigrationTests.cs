using BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;
using Npgsql;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class AssociationReviewCleanupMigrationTests
{
    [PostgreSqlFact]
    public async Task Cleanup_preserves_establishment_metadata_and_history_while_removing_only_retired_review_storage()
    {
        var migration = new RetireAssociationReviewArtifacts();
        Assert.Equal(new[] { "association_registration_documents", "association_registration_information_requests" },
            migration.UpOperations.OfType<DropTableOperation>().Select(operation => operation.Name).Order().ToArray());
        Assert.Equal(new[] { "rejection_reason", "submitted_at" },
            migration.UpOperations.OfType<DropColumnOperation>().Select(operation => operation.Name).Order().ToArray());
        var timestampRename = Assert.Single(migration.UpOperations.OfType<RenameColumnOperation>(),
            operation => operation.NewName == "established_at");
        Assert.Equal("reviewed_at", timestampRename.Name);
        var actorRename = Assert.Single(migration.UpOperations.OfType<RenameColumnOperation>(),
            operation => operation.NewName == "established_by_account_id");
        Assert.Equal("reviewed_by_account_id", actorRename.Name);

        using var database = new PostgreSqlTestDatabase("0");
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE association_registrations (association_registration_id TEXT PRIMARY KEY,
                approved_tenant_id TEXT, submitted_by_account_id TEXT, status TEXT,
                reviewed_at TEXT, reviewed_by_account_id TEXT, submitted_at TEXT, rejection_reason TEXT);
            CREATE TABLE association_registration_history (to_status TEXT, reason TEXT);
            INSERT INTO association_registrations VALUES ('linked','tenant','owner','APPROVED','2026-10-12','sa',NULL,NULL);
            INSERT INTO association_registrations VALUES ('legacy',NULL,'other','REJECTED',NULL,NULL,NULL,'old reason');
            INSERT INTO association_registration_history VALUES ('APPROVED','historical evidence');
            """;
        await command.ExecuteNonQueryAsync();
        command.CommandText = Assert.Single(migration.UpOperations.OfType<SqlOperation>()).Sql;
        await command.ExecuteNonQueryAsync();
        foreach (var operation in migration.UpOperations.OfType<RenameColumnOperation>())
        {
            command.CommandText = $"ALTER TABLE {operation.Table} RENAME COLUMN {operation.Name} TO {operation.NewName};";
            await command.ExecuteNonQueryAsync();
        }
        foreach (var operation in migration.UpOperations.OfType<DropColumnOperation>())
        {
            command.CommandText = $"ALTER TABLE {operation.Table} DROP COLUMN {operation.Name};";
            await command.ExecuteNonQueryAsync();
        }
        command.CommandText = "SELECT status || ':' || established_at || ':' || established_by_account_id || ':' || approved_tenant_id || ':' || submitted_by_account_id FROM association_registrations WHERE association_registration_id='linked'";
        Assert.Equal("ESTABLISHED:2026-10-12:sa:tenant:owner", await command.ExecuteScalarAsync());
        command.CommandText = "SELECT status FROM association_registrations WHERE association_registration_id='legacy'";
        Assert.Equal("PENDING_CREATION", await command.ExecuteScalarAsync());
        command.CommandText = "SELECT to_status || ':' || reason FROM association_registration_history";
        Assert.Equal("APPROVED:historical evidence", await command.ExecuteScalarAsync());
    }
}
