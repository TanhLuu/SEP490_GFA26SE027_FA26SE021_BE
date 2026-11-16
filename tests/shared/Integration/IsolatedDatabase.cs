using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.Testing.Integration;

/// <summary>Only databases created by this fixture are eligible for removal. Never reads application .env files.</summary>
public abstract class IsolatedDatabase<TContext> : IAsyncLifetime where TContext : DbContext
{
    protected virtual string DatabaseName { get; } = "it_" + Guid.NewGuid().ToString("N");
    private bool created;
    private string admin = "";
    public string ConnectionString { get; private set; } = "";
    public abstract TContext Open();
    protected virtual Task SeedAsync(TContext context) => Task.CompletedTask;
    protected virtual bool InitializeSchema => true;
    public async Task InitializeAsync()
    {
        admin = Environment.GetEnvironmentVariable("BIZCONNECT_IT_ADMIN")
            ?? throw new InvalidOperationException("Run tests/integration/run-integration.ps1 to provision the isolated PostgreSQL container.");
        var connection = new NpgsqlConnectionStringBuilder(admin);
        if (connection.Host != "127.0.0.1" || connection.Database != "postgres" || connection.ApplicationName != "bizconnect-it")
            throw new InvalidOperationException("Integration admin must explicitly name the isolated local test cluster.");
        var database = DatabaseName;
        if (!System.Text.RegularExpressions.Regex.IsMatch(database, "^it_[0-9a-f]{32}$") && database is not ("b2b_networking_db" or "insights_audit_db"))
            throw new InvalidOperationException("Unexpected fixture database name.");
        await using var server = new NpgsqlConnection(admin);
        await server.OpenAsync();
        if (InitializeSchema)
        {
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", server);
            await command.ExecuteNonQueryAsync();
        }
        else
        {
            await using var exists = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM pg_database WHERE datname=$1)", server);
            exists.Parameters.AddWithValue(database);
            if ((bool)(await exists.ExecuteScalarAsync())!) throw new InvalidOperationException("Startup fixture database already exists.");
        }
        created = true;
        connection.Database = database;
        ConnectionString = connection.ConnectionString;
        if (!InitializeSchema) return;
        await using var context = Open();
        await context.Database.MigrateAsync();
        await SeedAsync(context);
    }
    public async Task DisposeAsync()
    {
        if (!created) return; // A pre-existing database could not have been created and is never removed.
        var database = DatabaseName;
        NpgsqlConnection.ClearAllPools();
        await using var server = new NpgsqlConnection(admin);
        await server.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)", server);
        await command.ExecuteNonQueryAsync();
    }
    public async Task Execute(string sql)
    {
        await using var c = new NpgsqlConnection(ConnectionString); await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c); await cmd.ExecuteNonQueryAsync();
    }
    public async Task<object?> Scalar(string sql)
    {
        await using var c = new NpgsqlConnection(ConnectionString); await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c); return await cmd.ExecuteScalarAsync();
    }
    public static async Task<PostgresException> Reject(Func<Task> action, string sqlState)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(action);
        var pg = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(sqlState, pg.SqlState); return pg;
    }
}
