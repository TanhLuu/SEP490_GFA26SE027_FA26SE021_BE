using System.Data.Common;
using System.Text.RegularExpressions;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(PostgresFixture.Variable)))
            Skip = "Real PostgreSQL not configured; NOT_VERIFIED. Use scripts/verify-postgres.ps1.";
    }
}

[CollectionDefinition("PostgreSQL", DisableParallelization = true)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;

public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Variable = "COMMUNITYEVENT_POSTGRES_TEST_CONNECTION";
    private string _connection = "";
    public string Version { get; private set; } = "";
    public bool WasEmpty { get; private set; }
    public string[] Migrations { get; private set; } = [];
    public async Task InitializeAsync()
    {
        var connection = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrWhiteSpace(connection)) return;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        if (settings.Database is null || !Regex.IsMatch(settings.Database, "^communityevent_test_[a-f0-9]{32}$"))
            throw new InvalidOperationException("Unsafe test database name. A dedicated communityevent_test_<32 hex> database is required.");
        settings.IncludeErrorDetail = false;
        _connection = settings.ConnectionString;
        await using var conn = new NpgsqlConnection(_connection);
        await conn.OpenAsync();
        await using (var command = new NpgsqlCommand("""
            SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname NOT IN ('pg_catalog', 'information_schema')
              AND n.nspname NOT LIKE 'pg_toast%' AND c.relkind IN ('r','p','v','m','f','S')
            """, conn))
            WasEmpty = (long)(await command.ExecuteScalarAsync())! == 0;
        if (!WasEmpty) throw new InvalidOperationException("Test database must be empty. No migration, deletion or cleanup was attempted.");
        await using (var command = new NpgsqlCommand("SELECT version()", conn))
            Version = (string)(await command.ExecuteScalarAsync())!;
        await using var db = NewDb();
        Migrations = db.Database.GetMigrations().ToArray();
        await db.Database.MigrateAsync();
    }
    public string Connection => _connection;
    public CommunityEventDbContext NewDb(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql(_connection).AddInterceptors(interceptors).Options);
    internal ContentTestHost Host(TimeProvider? clock = null, params IInterceptor[] interceptors) =>
        new(useEventFake: true, useVotingFake: true, clock: clock, postgresConnection: _connection, postgresInterceptors: interceptors);
    public async Task<List<string[]>> Query(string sql)
    {
        await using var connection = new NpgsqlConnection(_connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string[]>();
        while (await reader.ReadAsync())
            rows.Add(Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? "" : reader.GetValue(i).ToString()!).ToArray());
        return rows;
    }
    // No DROP/EnsureDeleted: externally supplied databases remain under the caller's ownership.
    public Task DisposeAsync() => Task.CompletedTask;
}

// Both operations arrive at the actual PostgreSQL statement before either proceeds.
// Timeouts fail the test instead of hanging; no arbitrary sleeps or production hooks.
internal sealed class PostgresRaceGate(string match = "FOR UPDATE") : DbCommandInterceptor
{
    private TaskCompletionSource? _ready;
    private int _arrivals;
    private readonly HashSet<Guid> _connections = [];
    public int Arrivals => _arrivals;
    public int Connections { get { lock (_connections) return _connections.Count; } }
    public void Arm()
    {
        _arrivals = 0;
        lock (_connections) _connections.Clear();
        _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        var ready = _ready;
        if (ready is not null && command.CommandText.Replace("\"", "").Contains(match, StringComparison.Ordinal))
        {
            int arrival;
            // One rendezvous per Arm: later locks in the same paid-registration operation are not new racers.
            lock (_connections)
            {
                if (_arrivals >= 2) return result;
                arrival = ++_arrivals;
                _connections.Add(eventData.ConnectionId);
            }
            if (arrival == 2) ready.TrySetResult();
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        }
        return result;
    }
}
