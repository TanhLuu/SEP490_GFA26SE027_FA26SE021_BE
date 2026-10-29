using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.Report5;

/// <summary>Only databases created by this fixture are eligible for removal. Never reads application .env files.</summary>
public abstract class Report5Postgres<TContext> : IAsyncLifetime where TContext : DbContext
{
    protected virtual string DatabaseName { get; } = "report5_it_" + Guid.NewGuid().ToString("N");
    private bool created;
    private string admin = "";
    public string ConnectionString { get; private set; } = "";
    public abstract TContext Open();
    public async Task InitializeAsync()
    {
        admin = Environment.GetEnvironmentVariable("BIZCONNECT_IT_ADMIN")
            ?? throw new InvalidOperationException("Run tests/report5-integration/run.ps1 to provision the isolated PostgreSQL container.");
        var connection = new NpgsqlConnectionStringBuilder(admin);
        if (connection.Host != "127.0.0.1" || connection.Database != "postgres" || connection.ApplicationName != "report5-isolated")
            throw new InvalidOperationException("Integration admin must explicitly name the isolated local test cluster.");
        var database = DatabaseName;
        if (!System.Text.RegularExpressions.Regex.IsMatch(database, "^report5_it_[0-9a-f]{32}$") && database is not ("b2b_networking_db" or "insights_audit_db"))
            throw new InvalidOperationException("Unexpected fixture database name.");
        await using var server = new NpgsqlConnection(admin);
        await server.OpenAsync();
        await using (var command = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", server)) await command.ExecuteNonQueryAsync();
        created = true;
        connection.Database = database;
        ConnectionString = connection.ConnectionString;
        await using var context = Open();
        await context.Database.MigrateAsync();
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
