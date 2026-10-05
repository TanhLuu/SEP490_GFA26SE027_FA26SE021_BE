using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[CollectionDefinition("PostgreSQL")]
public sealed class PostgreSqlCollection : ICollectionFixture<PostgreSqlFixture> { }

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly string container = "bizconnect-billing-tests-" + Guid.NewGuid().ToString("N");
    private string connection = string.Empty;

    public async Task InitializeAsync()
    {
        try
        {
            await Docker("run", "--detach", "--name", container, "--publish", "127.0.0.1::5432",
                "--env", "POSTGRES_USER=billing_persistence_test", "--env", "POSTGRES_PASSWORD=disposable_test_only",
                "--env", "POSTGRES_DB=postgres", "pgvector/pgvector:pg18");
            var binding = (await Docker("port", container, "5432/tcp")).Trim();
            var port = int.Parse(binding[(binding.LastIndexOf(':') + 1)..]);
            connection = new NpgsqlConnectionStringBuilder
            {
                Host = IPAddress.Loopback.ToString(), Port = port, Database = "postgres",
                Username = "billing_persistence_test", Password = "disposable_test_only", Timeout = 2, Pooling = false
            }.ConnectionString;
            // These credentials belong only to a test-owned container, never the developer's database.
            for (var attempt = 0; attempt < 60; attempt++)
            {
                try
                {
                    await using var probe = new NpgsqlConnection(connection);
                    await probe.OpenAsync();
                    return;
                }
                catch (NpgsqlException) when (attempt < 59) { await Task.Delay(500); }
            }
            throw new InvalidOperationException("Disposable PostgreSQL did not become available.");
        }
        catch
        {
            await Docker("rm", "--force", "--volumes", container);
            throw;
        }
    }

    public async Task<TestDatabase> CreateDatabaseAsync()
    {
        var name = "billing_test_" + Guid.NewGuid().ToString("N");
        await ExecuteAdmin($"CREATE DATABASE {name}");
        var database = new TestDatabase(this, name, new NpgsqlConnectionStringBuilder(connection) { Database = name }.ConnectionString);
        try
        {
            await using var db = database.OpenContext();
            await db.Database.MigrateAsync();
            return database;
        }
        catch { await database.DisposeAsync(); throw; }
    }

    internal async Task DropDatabase(string name)
    {
        if (!Regex.IsMatch(name, "^billing_test_[a-f0-9]{32}$")) throw new InvalidOperationException("Invalid test-owned database name.");
        await ExecuteAdmin($"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
    }

    private async Task ExecuteAdmin(string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        await command.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync() => await Docker("rm", "--force", "--volumes", container);

    private static async Task<string> Docker(params string[] arguments)
    {
        var start = new ProcessStartInfo("docker") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Docker could not start.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var result = await output;
        var failure = await error;
        if (process.ExitCode != 0) throw new InvalidOperationException("Disposable Docker operation failed: " + failure);
        return result;
    }
}

public sealed class TestDatabase(PostgreSqlFixture fixture, string name, string connection) : IAsyncDisposable
{
    public string ConnectionString => connection;
    public BillingPaymentDbContext OpenContext() => new(new DbContextOptionsBuilder<BillingPaymentDbContext>().UseNpgsql(connection).Options);

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        return (T)(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException("Expected a scalar result."));
    }

    public async Task<IReadOnlyList<string>> StringsAsync(string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        await using var reader = await command.ExecuteReaderAsync();
        var result = new List<string>();
        while (await reader.ReadAsync()) result.Add(reader.GetString(0));
        return result;
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        await command.ExecuteNonQueryAsync();
    }

    public ValueTask DisposeAsync() => new(fixture.DropDatabase(name));
}
