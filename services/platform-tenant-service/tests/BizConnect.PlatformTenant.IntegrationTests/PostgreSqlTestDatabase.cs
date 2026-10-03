using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

// Avoid unrelated schema DDL racing pg_catalog inspection. Each race test still uses concurrent connections.
[CollectionDefinition("PostgreSql verification", DisableParallelization = true)]
public sealed class PostgreSqlVerificationCollection;

public sealed class PostgreSqlFactAttribute : FactAttribute
{
    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")))
            Skip = "PostgreSQL environment connection is not configured; this is not a PostgreSQL PASS.";
    }
}

// Async-local opt-in lets existing characterization flows run unchanged on the real provider.
public sealed class PostgreSqlTestScope : IDisposable
{
    private static readonly AsyncLocal<bool> EnabledValue = new();
    private readonly bool _previous = EnabledValue.Value;
    public static bool Enabled => EnabledValue.Value;
    public PostgreSqlTestScope() => EnabledValue.Value = true;
    public void Dispose() => EnabledValue.Value = _previous;
}

internal sealed class PostgreSqlTestDatabase : IDisposable
{
    private readonly string _schema = "ptfix5_" + Guid.NewGuid().ToString("N");
    private bool _created;
    internal string ConnectionString { get; }

    internal static string ValidatedConnection()
    {
        var value = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("PostgreSQL connection is not configured.");
        var builder = new NpgsqlConnectionStringBuilder(value);
        if (builder.Database != "platform_tenant_db_test")
            throw new InvalidOperationException("Only the explicitly authorized platform_tenant_db_test database is allowed.");
        builder.IncludeErrorDetail = false;
        builder.Pooling = false;
        builder.SearchPath = "public";
        return builder.ConnectionString;
    }

    internal PostgreSqlTestDatabase(string? targetMigration = null)
    {
        var builder = new NpgsqlConnectionStringBuilder(ValidatedConnection()) { SearchPath = _schema };
        ConnectionString = builder.ConnectionString;
        using var connection = new NpgsqlConnection(ValidatedConnection());
        connection.Open();
        // Random, test-owned identifier; never IF NOT EXISTS (never adopt an existing schema).
        using var command = new NpgsqlCommand($"CREATE SCHEMA \"{_schema}\"", connection);
        command.ExecuteNonQuery();
        _created = true;
        try
        {
            using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>()
                .UseNpgsql(ConnectionString, options => options.MigrationsHistoryTable("__EFMigrationsHistory", _schema)).Options);
            if (targetMigration is null) db.Database.Migrate();
            else db.GetService<IMigrator>().Migrate(targetMigration);
        }
        catch { Dispose(); throw; }
    }

    public void Dispose()
    {
        if (!_created) return;
        if (!_schema.StartsWith("ptfix5_", StringComparison.Ordinal) || !Guid.TryParseExact(_schema[7..], "N", out _))
            throw new InvalidOperationException("Unsafe test cleanup identifier.");
        using var connection = new NpgsqlConnection(ValidatedConnection());
        connection.Open();
        using var command = new NpgsqlCommand($"DROP SCHEMA \"{_schema}\" CASCADE", connection);
        command.ExecuteNonQuery();
        _created = false;
    }
}
