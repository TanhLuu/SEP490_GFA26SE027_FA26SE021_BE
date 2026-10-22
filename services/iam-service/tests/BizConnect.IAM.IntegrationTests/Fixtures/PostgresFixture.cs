using System.Text.RegularExpressions;
using System.Net.Sockets;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Fixtures;

// A run owns only this random schema; public and other schemas are never modified.
public sealed class PostgresFixture : IAsyncLifetime
{
    private bool _migrate = true;

    /// <summary>Schema only; the caller applies migrations itself (upgrade-path tests).</summary>
    public static PostgresFixture Unmigrated() => new() { _migrate = false };

    public string Schema { get; } = "iam_test_" + Guid.NewGuid().ToString("N");
    private string _connectionString = null!;
    private bool _created;
    public string ConnectionString => _connectionString;

    public IAMDbContext CreateContext() => new(new DbContextOptionsBuilder<IAMDbContext>()
        .UseNpgsql(_connectionString, options =>
            options.MigrationsHistoryTable("__EFMigrationsHistory", Schema)).Options);

    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable("IAM_TEST_DB_CONNECTION")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? throw new InvalidOperationException(
                "Persistence tests require IAM_TEST_DB_CONNECTION or ConnectionStrings__DefaultConnection. No tests are silently skipped.");
        var builder = new NpgsqlConnectionStringBuilder(configured)
        {
            SearchPath = Schema,
            // The unique SearchPath makes each fixture's pool distinct. Reuse sockets within that schema
            // to avoid exhausting Windows ephemeral ports during repeated full-suite runs.
            Pooling = true,
            MaxPoolSize = 16,
            ConnectionIdleLifetime = 30,
            ConnectionPruningInterval = 10,
            IncludeErrorDetail = false
        };
        if (builder.Database != "iam_db")
            throw new InvalidOperationException("Persistence tests must connect to the IAM-owned iam_db.");
        _connectionString = builder.ConnectionString;
        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await RetryLocalSocketAsync(() => connection.OpenAsync());
            await using var command = new NpgsqlCommand($"CREATE SCHEMA \"{Schema}\"", connection);
            await command.ExecuteNonQueryAsync();
            _created = true;
            await using var context = CreateContext();
            if (!_migrate) return;
            // Npgsql's migration existence probe opens an unpooled socket even when this fixture uses pooling.
            // Retry only Windows address-in-use during setup; SQL/authentication and all test assertions still fail normally.
            await RetryLocalSocketAsync(() => context.Database.MigrateAsync());
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        if (!_created) return;
        if (!Regex.IsMatch(Schema, "^iam_test_[a-f0-9]{32}$"))
            throw new InvalidOperationException("Refusing cleanup of a non-test schema.");
        await using var connection = new NpgsqlConnection(_connectionString);
        await RetryLocalSocketAsync(() => connection.OpenAsync());
        await using var command = new NpgsqlCommand($"DROP SCHEMA \"{Schema}\" CASCADE", connection);
        try
        {
            await command.ExecuteNonQueryAsync();
            _created = false;
        }
        finally
        {
            // Clear only this fixture's pool; never interrupt connections owned by another test or application.
            NpgsqlConnection.ClearPool(connection);
        }
    }

    private static async Task RetryLocalSocketAsync(Func<Task> work)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { await work(); return; }
            catch (NpgsqlException error) when (attempt < 3 && error.InnerException is SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse })
            {
                await Task.Delay(TimeSpan.FromSeconds(1 << attempt));
            }
        }
    }
}
