using System.Text.RegularExpressions;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

// Every workflow rebuilds the one disposable test database, so workflows run one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace BizConnect.Notification.IntegrationTests;

/// <summary>Each workflow starts from a freshly migrated disposable database: platform-wide tables are schema-qualified
/// to public (association data may live in t_&lt;tenant&gt; schemas), so a workflow cannot be confined to a schema of a
/// shared database. Only <c>notification_db_test</c> is accepted, or <c>notification_db</c> inside CI's throwaway
/// PostgreSQL container. Always as notification_user, never a PostgreSQL administrator.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public string Schema => "public";
    public string ConnectionString { get; private set; } = null!;
    public NotificationDbContext Context() => new(new DbContextOptionsBuilder<NotificationDbContext>().UseNpgsql(ConnectionString,
        options => options.MigrationsHistoryTable("__EFMigrationsHistory", Schema)).Options);
    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable("NOTIFICATION_TEST_DB_CONNECTION")
            ?? throw new InvalidOperationException("Set NOTIFICATION_TEST_DB_CONNECTION; PostgreSQL tests are never silently skipped.");
        var builder = new NpgsqlConnectionStringBuilder(configured) { MaxPoolSize = 12, IncludeErrorDetail = false };
        builder.Remove("Search Path");
        var disposable = builder.Database == "notification_db_test"
            || (builder.Database == "notification_db" && Environment.GetEnvironmentVariable("CI") == "true");
        if (!disposable || builder.Username != "notification_user")
            throw new InvalidOperationException("Tests require the disposable notification_db_test (or CI's notification_db) as notification_user.");
        ConnectionString = builder.ConnectionString;
        await ResetAsync();
        await using var context = Context();
        await context.Database.MigrateAsync();
    }
    public Task DisposeAsync()
    {
        using var connection = new NpgsqlConnection(ConnectionString); NpgsqlConnection.ClearPool(connection);
        return Task.CompletedTask;
    }
    /// <summary>Empties the disposable database: association schemas left by a previous workflow, then public.</summary>
    private async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString); await connection.OpenAsync();
        var schemas = new List<string>();
        await using (var command = new NpgsqlCommand("SELECT nspname FROM pg_namespace WHERE nspname ~ '^t_[0-9a-f]{32}$'", connection))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) schemas.Add(reader.GetString(0));
        foreach (var schema in schemas.Where(s => Regex.IsMatch(s, "^t_[0-9a-f]{32}$")))
            await using (var drop = new NpgsqlCommand($"DROP SCHEMA \"{schema}\" CASCADE", connection)) await drop.ExecuteNonQueryAsync();
        await using var reset = new NpgsqlCommand("DROP SCHEMA public CASCADE; CREATE SCHEMA public;", connection);
        await reset.ExecuteNonQueryAsync();
    }
    public async Task<object?> SqlAsync(string sql, params object[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString); await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var value in parameters) command.Parameters.AddWithValue(value);
        return await command.ExecuteScalarAsync();
    }
}
