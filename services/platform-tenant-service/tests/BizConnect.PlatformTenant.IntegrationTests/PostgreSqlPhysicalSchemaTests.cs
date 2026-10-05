using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Trait("Category", "PostgreSql")]
[Collection("PostgreSql verification")]
public sealed class PostgreSqlPhysicalSchemaTests(ITestOutputHelper output)
{
    [PostgreSqlFact]
    [Trait("Category", "Critical")]
    public async Task PublicSchema_MatchesMigrationsModelTypesKeysAndIndexes_ReadOnly()
    {
        var connectionString = PostgreSqlTestDatabase.ValidatedConnection();
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction))
            await readOnly.ExecuteNonQueryAsync();
        await using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql(connectionString).Options);
        Assert.True(db.Database.IsNpgsql());
        var expectedMigrations = db.Database.GetMigrations().ToArray();
        Assert.Equal(7, expectedMigrations.Length);
        Assert.Equal(expectedMigrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        output.WriteLine("PostgreSQL " + connection.PostgreSqlVersion + "; database=platform_tenant_db_test; public schema read-only audit");
        foreach (var migration in expectedMigrations) output.WriteLine("APPLIED " + migration);

        var columns = await Rows(connection, transaction, """
            SELECT c.relname, a.attname, format_type(a.atttypid,a.atttypmod), a.attnotnull::text
            FROM pg_attribute a JOIN pg_class c ON c.oid=a.attrelid JOIN pg_namespace n ON n.oid=c.relnamespace
            WHERE n.nspname='public' AND c.relkind='r' AND a.attnum>0 AND NOT a.attisdropped
            ORDER BY c.relname,a.attnum
            """);
        var physicalTables = columns.Select(r => r[0]).Distinct().Where(t => t != "__EFMigrationsHistory").Order().ToArray();
        var entities = db.Model.GetEntityTypes().ToArray();
        var expectedTables = entities.Select(e => e.GetTableName()!).Distinct().Order().ToArray();
        Assert.Equal(24, expectedTables.Length);
        Assert.Equal(expectedTables, physicalTables);
        var constraints = await Rows(connection, transaction, """
            SELECT t.relname,c.conname,c.contype::text,pg_get_constraintdef(c.oid),
                   COALESCE(rn.nspname,''),COALESCE(rt.relname,''),c.confdeltype::text
            FROM pg_constraint c JOIN pg_class t ON t.oid=c.conrelid JOIN pg_namespace n ON n.oid=t.relnamespace
            LEFT JOIN pg_class rt ON rt.oid=c.confrelid LEFT JOIN pg_namespace rn ON rn.oid=rt.relnamespace
            WHERE n.nspname='public' AND c.contype IN ('p','f')
            """);
        var indexes = await Rows(connection, transaction, """
            SELECT t.relname,i.relname,x.indisunique::text,pg_get_indexdef(x.indexrelid),COALESCE(pg_get_expr(x.indpred,x.indrelid),'')
            FROM pg_index x JOIN pg_class t ON t.oid=x.indrelid JOIN pg_class i ON i.oid=x.indexrelid
            JOIN pg_namespace n ON n.oid=t.relnamespace WHERE n.nspname='public'
            """);
        foreach (var entity in entities)
        {
            var table = entity.GetTableName()!;
            var identifier = StoreObjectIdentifier.Table(table, entity.GetSchema());
            var properties = entity.GetProperties().ToArray();
            Assert.Equal(properties.Select(p => p.GetColumnName(identifier)).Order(), columns.Where(r => r[0] == table).Select(r => r[1]).Order());
            foreach (var property in properties)
            {
                var column = Assert.Single(columns, r => r[0] == table && r[1] == property.GetColumnName(identifier));
                Assert.Equal(NormalizeType(property.GetColumnType()!), NormalizeType(column[2]));
                Assert.Equal(!property.IsNullable, column[3] == "true");
            }
            var primaryKey = Assert.Single(constraints, r => r[0] == table && r[2] == "p");
            Assert.Equal(entity.FindPrimaryKey()!.GetName(), primaryKey[1]);
            foreach (var keyProperty in entity.FindPrimaryKey()!.Properties)
                Assert.Contains(keyProperty.GetColumnName(identifier)!, primaryKey[3]);
            foreach (var fk in entity.GetForeignKeys())
            {
                var actual = Assert.Single(constraints, r => r[0] == table && r[1] == fk.GetConstraintName());
                Assert.Equal("public", actual[4]);
                Assert.Equal(fk.PrincipalEntityType.GetTableName(), actual[5]);
                var expectedDelete = fk.DeleteBehavior switch { DeleteBehavior.Restrict => "r", DeleteBehavior.Cascade => "c", DeleteBehavior.SetNull => "n", _ => "a" };
                Assert.Equal(expectedDelete, actual[6]);
                foreach (var property in fk.Properties) Assert.Contains(property.GetColumnName(identifier)!, actual[3]);
            }
            Assert.Equal(entity.GetForeignKeys().Count(), constraints.Count(r => r[0] == table && r[2] == "f"));
            foreach (var index in entity.GetIndexes())
            {
                // PostgreSQL truncates explicit ASCII identifiers at NAMEDATALEN-1 (63).
                var configuredName = index.GetDatabaseName()!;
                var physicalName = configuredName[..Math.Min(configuredName.Length, 63)];
                var actual = Assert.Single(indexes, r => r[0] == table && r[1] == physicalName);
                if (physicalName != configuredName) output.WriteLine($"IDENTIFIER_TRUNCATED {configuredName} -> {physicalName}");
                Assert.Equal(index.IsUnique, actual[2] == "true");
                foreach (var property in index.Properties) Assert.Contains(property.GetColumnName(identifier)!, actual[3]);
                Assert.Equal(NormalizeFilter(index.GetFilter() ?? ""), NormalizeFilter(actual[4]));
            }
            output.WriteLine($"VERIFIED {table}: {properties.Length} columns, PK, {entity.GetForeignKeys().Count()} FKs, {entity.GetIndexes().Count()} indexes");
        }
        foreach (var extension in new[] { "operation", "cancel_at_period_end", "cancellation_reason", "cancelled_at" })
            Assert.Contains(columns, r => r[0] == "tenant_subscriptions" && r[1] == extension);
        Assert.Contains(columns, r => r[0] == "outbox_messages" && r[1] == "next_attempt_at");
        Assert.Contains(columns, r => r[0] == "outbox_messages" && r[1] == "claim_token" && r[2] == "uuid" && r[3] == "false");
        Assert.Contains(columns, r => r[0] == "outbox_messages" && r[1] == "lease_until" && r[2] == "timestamp with time zone" && r[3] == "false");
        foreach (var table in new[] { "inbox_messages", "outbox_messages" })
            Assert.Equal("jsonb", Assert.Single(columns, r => r[0] == table && r[1] == "payload")[2]);
        Assert.All(constraints.Where(r => r[2] == "f"), fk => Assert.Contains(fk[5], expectedTables));
        output.WriteLine("IMPLEMENTATION_EXTENSION_PRESENT: five PT-Fix 4B fields plus two PT-Fix 6B claim fields; central database-document synchronization pending.");
        foreach (var index in indexes.Where(r => r[2] == "true")) output.WriteLine(index[3]);
        var residualSchemas = await Rows(connection, transaction,
            "SELECT nspname FROM pg_namespace WHERE nspname ~ '^ptfix5_[0-9a-f]{32}$'");
        Assert.Empty(residualSchemas);
        output.WriteLine("CLEANUP_PASS: no residual ptfix5 test schemas; public has 24 owned tables plus migration history.");
        await transaction.RollbackAsync();
    }

    private static string NormalizeType(string value) => value.Replace("character varying", "varchar", StringComparison.Ordinal);
    private static string NormalizeFilter(string value) => Regex.Replace(value.Replace("::text", "", StringComparison.Ordinal), "[\\s()\"]", "").ToUpperInvariant();

    private static async Task<List<string[]>> Rows(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string[]>();
        while (await reader.ReadAsync()) rows.Add(Enumerable.Range(0, reader.FieldCount).Select(reader.GetString).ToArray());
        return rows;
    }
}
