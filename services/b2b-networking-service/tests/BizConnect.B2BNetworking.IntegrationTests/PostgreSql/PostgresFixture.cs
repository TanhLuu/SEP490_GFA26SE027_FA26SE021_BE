using System.Diagnostics;
using System.Data;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests.PostgreSql;

[CollectionDefinition("PostgresVerification", DisableParallelization = true)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture> { }

// One temporary server per suite; every case gets a newly created database and real migrations.
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly HashSet<string> ownedDatabases = [];
    private string admin = "";
    private string? cluster;
    private string? binaries;
    public string ServerVersion { get; private set; } = "";
    public string FullVersion { get; private set; } = "";
    public string Source { get; private set; } = "";
    public static string ArtifactDirectory => Path.Combine(FindServiceRoot(), ".artifacts", "postgres");
    public async Task InitializeAsync()
    {
        // Optional explicitly supplied disposable server (including a Docker/Testcontainers server).
        var supplied = Environment.GetEnvironmentVariable("B2B_POSTGRES_TEST_ADMIN");
        if (!string.IsNullOrWhiteSpace(supplied))
        {
            var config = new NpgsqlConnectionStringBuilder(supplied);
            if (config.Database != "postgres" || config.Host is not ("127.0.0.1" or "localhost" or "::1"))
                throw new InvalidOperationException("Verification admin must target localhost/postgres; only generated databases will be touched.");
            config.IncludeErrorDetail = false;
            admin = config.ConnectionString; Source = "Explicit disposable localhost test server";
        }
        else
        {
            binaries = FindBinaries();
            cluster = Path.Combine(Path.GetTempPath(), "b2b_verification_cluster_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(cluster);
            var username = "b2b_test_" + Guid.NewGuid().ToString("N");
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var passwordFile = Path.Combine(cluster, "init-password");
            await File.WriteAllTextAsync(passwordFile, password);
            try
            {
                await RunAsync("initdb", "-D", Path.Combine(cluster, "data"), "-U", username, "--pwfile", passwordFile,
                    "--auth-host=scram-sha-256", "--auth-local=scram-sha-256", "--encoding=UTF8", "--no-locale");
            }
            finally { File.Delete(passwordFile); }
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start(); var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
            await File.AppendAllTextAsync(Path.Combine(cluster, "data", "postgresql.conf"),
                "\nlog_statement = 'none'\nlog_min_error_statement = 'panic'\nlog_parameter_max_length_on_error = 0\n");
            await RunAsync("pg_ctl", "-D", Path.Combine(cluster, "data"), "-l", Path.Combine(cluster, "server.log"),
                "-o", $"-h 127.0.0.1 -p {port}", "-w", "-t", "30", "start");
            admin = new NpgsqlConnectionStringBuilder
            {
                Host = "127.0.0.1",
                Port = port,
                Database = "postgres",
                Username = username,
                Password = password,
                Timeout = 10,
                CommandTimeout = 30,
                IncludeErrorDetail = false
            }.ConnectionString;
            Source = "Local temporary PostgreSQL cluster, SCRAM random credentials";
        }
        await using var connection = new NpgsqlConnection(admin);
        await connection.OpenAsync();
        ServerVersion = (string)(await new NpgsqlCommand("SHOW server_version", connection).ExecuteScalarAsync())!;
        FullVersion = (string)(await new NpgsqlCommand("SELECT version()", connection).ExecuteScalarAsync())!;
        Directory.CreateDirectory(ArtifactDirectory);
        await File.WriteAllTextAsync(Path.Combine(ArtifactDirectory, "environment.json"),
            JsonSerializer.Serialize(new { ServerVersion, FullVersion, Source }, new JsonSerializerOptions { WriteIndented = true }));
    }
    public async Task<PostgresDatabase> DatabaseAsync()
    {
        var name = "b2b_verification_" + Guid.NewGuid().ToString("N");
        await using var connection = new NpgsqlConnection(admin); await connection.OpenAsync();
        await new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection).ExecuteNonQueryAsync();
        ownedDatabases.Add(name);
        var cs = new NpgsqlConnectionStringBuilder(admin) { Database = name };
        var database = new PostgresDatabase(this, cs.ConnectionString, name);
        await using var db = database.Context();
        await using var empty = await database.OpenAsync();
        if (await new NpgsqlCommand("SELECT count(*) FROM information_schema.tables WHERE table_schema='public'", empty).ExecuteScalarAsync() is not long count || count != 0)
            throw new InvalidOperationException("Verification database did not start empty.");
        await db.Database.MigrateAsync();
        return database;
    }
    internal async Task DropAsync(string name, string connectionString)
    {
        if (!Regex.IsMatch(name, "^b2b_verification_[a-f0-9]{32}$") || !ownedDatabases.Contains(name) ||
            new NpgsqlConnectionStringBuilder(connectionString).Database != name)
            throw new InvalidOperationException("Refusing cleanup of a database not created by this fixture.");
        using var pooled = new NpgsqlConnection(connectionString); NpgsqlConnection.ClearPool(pooled);
        await using var connection = new NpgsqlConnection(admin); await connection.OpenAsync();
        await new NpgsqlCommand($"DROP DATABASE \"{name}\" WITH (FORCE)", connection).ExecuteNonQueryAsync();
        ownedDatabases.Remove(name);
    }
    public async Task DisposeAsync()
    {
        try
        {
            foreach (var name in ownedDatabases.ToArray())
                await DropAsync(name, new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString);
        }
        finally
        {
            if (cluster is not null)
            {
                await RunAsync("pg_ctl", "-D", Path.Combine(cluster, "data"), "-m", "fast", "-w", "-t", "30", "stop");
                var expected = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                var actual = Path.GetFullPath(cluster);
                if (!actual.StartsWith(expected, StringComparison.OrdinalIgnoreCase) ||
                    !Path.GetFileName(actual).StartsWith("b2b_verification_cluster_", StringComparison.Ordinal))
                    throw new InvalidOperationException("Unsafe cluster cleanup path.");
                Directory.Delete(actual, true);
            }
        }
    }
    private async Task RunAsync(string program, params string[] args)
    {
        var executable = Path.Combine(binaries!, program + (OperatingSystem.IsWindows() ? ".exe" : ""));
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("PostgreSQL helper could not start.");
        using var drain = new CancellationTokenSource(TimeSpan.FromSeconds(50));
        var output = process.StandardOutput.ReadToEndAsync(drain.Token); var error = process.StandardError.ReadToEndAsync(drain.Token);
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(45));
        drain.CancelAfter(TimeSpan.FromSeconds(2));
        try { await Task.WhenAll(output, error); } catch (OperationCanceledException) { }
        // Do not print helper args/output: setup may mention paths or credentials.
        if (process.ExitCode != 0) throw new InvalidOperationException($"PostgreSQL helper {program} failed (exit {process.ExitCode}); no verification performed.");
    }
    private static string FindBinaries()
    {
        var configured = Environment.GetEnvironmentVariable("B2B_POSTGRES_BIN");
        IEnumerable<string> candidates = string.IsNullOrWhiteSpace(configured) ? [] : [configured];
        var installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PostgreSQL");
        if (OperatingSystem.IsWindows() && Directory.Exists(installed))
            candidates = candidates.Concat(Directory.GetDirectories(installed).OrderDescending().Select(x => Path.Combine(x, "bin")));
        candidates = candidates.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator));
        return candidates.FirstOrDefault(x => File.Exists(Path.Combine(x, "initdb" + (OperatingSystem.IsWindows() ? ".exe" : ""))) &&
            File.Exists(Path.Combine(x, "pg_ctl" + (OperatingSystem.IsWindows() ? ".exe" : ""))))
            ?? throw new InvalidOperationException("Real PostgreSQL required. Set B2B_POSTGRES_BIN or B2B_POSTGRES_TEST_ADMIN for a disposable server. Tests never skip.");
    }
    private static string FindServiceRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "BizConnect.B2BNetworking.sln"))) return d.FullName;
        throw new InvalidOperationException("B2B solution root not found.");
    }
}
public sealed class PostgresDatabase(PostgresFixture fixture, string connectionString, string name) : IAsyncDisposable
{
    public string ConnectionString => connectionString;
    public string Name => name;
    public B2BNetworkingDbContext Context(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<B2BNetworkingDbContext>().UseNpgsql(connectionString).AddInterceptors(interceptors).Options);
    public async Task<NpgsqlConnection> OpenAsync()
    {
        var c = new NpgsqlConnection(connectionString); await c.OpenAsync(); return c;
    }
    public ValueTask DisposeAsync() => new(fixture.DropAsync(name, connectionString));
}

// Normally gates before save; the context COMMIT regression gates after both physical saves.
public sealed class SaveRaceGate(bool afterSave = false) : SaveChangesInterceptor
{
    private int arrivals;
    private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly HashSet<DbContext> seen = [];
    public HashSet<int> BackendIds { get; } = [];
    public List<IsolationLevel> Isolations { get; } = [];
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e,
        InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (!afterSave) await ArriveAsync(e.Context!, ct);
        return result;
    }
    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData e, int result, CancellationToken ct = default)
    {
        if (afterSave) await ArriveAsync(e.Context!, ct);
        return result;
    }
    private async Task ArriveAsync(DbContext context, CancellationToken ct)
    {
        lock (seen)
        {
            if (!seen.Add(context)) return;
            BackendIds.Add(((NpgsqlConnection)context.Database.GetDbConnection()).ProcessID);
            Isolations.Add(context.Database.CurrentTransaction!.GetDbTransaction().IsolationLevel);
        }
        if (Interlocked.Increment(ref arrivals) == 2) release.TrySetResult();
        await release.Task.WaitAsync(TimeSpan.FromSeconds(30), ct);
    }
}
public sealed class FailAfterSave : SaveChangesInterceptor
{
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData e, int result, CancellationToken ct = default) =>
        throw new InvalidOperationException("Verification fault after actual PostgreSQL writes before commit.");
}
