using System.Text.RegularExpressions;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.Notification.IntegrationTests;

/// <summary>Each workflow owns only a random schema in notification_db. Public and other service databases are untouched.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public string Schema { get; } = "notification_test_" + Guid.NewGuid().ToString("N");
    public string ConnectionString { get; private set; } = null!;
    private bool created;
    public NotificationDbContext Context() => new(new DbContextOptionsBuilder<NotificationDbContext>().UseNpgsql(ConnectionString,
        options => options.MigrationsHistoryTable("__EFMigrationsHistory", Schema)).Options);
    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable("NOTIFICATION_TEST_DB_CONNECTION")
            ?? throw new InvalidOperationException("Set NOTIFICATION_TEST_DB_CONNECTION; PostgreSQL tests are never silently skipped.");
        var builder = new NpgsqlConnectionStringBuilder(configured) { SearchPath = Schema, MaxPoolSize = 12, IncludeErrorDetail = false };
        if (builder.Database != "notification_db" || builder.Username != "notification_user")
            throw new InvalidOperationException("Tests require notification_db/notification_user, never PostgreSQL admin.");
        ConnectionString = builder.ConnectionString;
        try
        {
            await SqlAsync($"CREATE SCHEMA \"{Schema}\""); created = true;
            await using var context = Context(); await context.Database.MigrateAsync();
        }
        catch { await DisposeAsync(); throw; }
    }
    public async Task DisposeAsync()
    {
        if (!created) return;
        if (!Regex.IsMatch(Schema, "^notification_test_[a-f0-9]{32}$")) throw new InvalidOperationException("Invalid owned test schema.");
        await SqlAsync($"DROP SCHEMA \"{Schema}\" CASCADE"); created = false;
        using var connection = new NpgsqlConnection(ConnectionString); NpgsqlConnection.ClearPool(connection);
    }
    public async Task<object?> SqlAsync(string sql, params object[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString); await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var value in parameters) command.Parameters.AddWithValue(value);
        return await command.ExecuteScalarAsync();
    }
}
