using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace BizConnect.Persistence;

/// <summary>Creates only this service's database and applies shipped migrations under a database lock.</summary>
public static class OwnedDatabase
{
    public static async Task InitializeAsync<T>(string connectionString, string? adminConnection,
        Func<DbContextOptions<T>, T> create, CancellationToken ct = default) where T : DbContext
    {
        var target = new NpgsqlConnectionStringBuilder(connectionString) { SearchPath = "public", Pooling = false };
        if (string.IsNullOrWhiteSpace(target.Database) || string.IsNullOrWhiteSpace(target.Username))
            throw new InvalidOperationException("Database and Username must be configured for the owned database.");
        await using var control = new NpgsqlConnection(target.ConnectionString);
        try { await control.OpenAsync(ct); }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.InvalidCatalogName)
        {
            var maintenance = new NpgsqlConnectionStringBuilder(string.IsNullOrWhiteSpace(adminConnection) ? connectionString : adminConnection)
                { Database = "postgres", Pooling = false };
            if (maintenance.Host != target.Host || maintenance.Port != target.Port)
                throw new InvalidOperationException("DatabaseAdmin must use the owned database's PostgreSQL server.");
            await using var server = new NpgsqlConnection(maintenance.ConnectionString);
            await server.OpenAsync(ct);
            await ExecuteAsync(server, "SELECT pg_advisory_lock(hashtextextended($1, 0))", ct, "bizconnect:create:" + target.Database);
            // Dedicated, non-pooled connection releases its session lock on disposal, including on failure.
            await using var exists = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM pg_database WHERE datname=$1)", server);
            exists.Parameters.AddWithValue(target.Database);
            if (!(bool)(await exists.ExecuteScalarAsync(ct))!)
            {
                using var identifiers = new NpgsqlCommandBuilder();
                await ExecuteAsync(server, "CREATE DATABASE " + identifiers.QuoteIdentifier(target.Database) +
                    " OWNER " + identifiers.QuoteIdentifier(target.Username), ct);
            }
            await control.OpenAsync(ct);
        }
        await ExecuteAsync(control, "SELECT pg_advisory_lock(hashtextextended($1, 0))", ct, "bizconnect:migrate");
        await ExecuteAsync(control, "SELECT set_config('app.tenant_scope','system',false), set_config('app.tenant_id','',false)", ct);
        // Use the locked connection itself: migrations run with public search_path and no request interceptors.
        var options = new DbContextOptionsBuilder<T>().UseNpgsql(control, o => o.CommandTimeout(300)).Options;
        await using var db = create(options);
        await db.Database.MigrateAsync(ct);
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken ct, params string[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 300 };
        foreach (var value in values) command.Parameters.AddWithValue(value);
        await command.ExecuteNonQueryAsync(ct);
    }

    public static IServiceCollection AddOwnedDatabase<T>(this IServiceCollection services,
        Func<DbContextOptions<T>, T> create) where T : DbContext
    {
        services.AddSingleton(create);
        services.AddHostedService<OwnedDatabaseStartup<T>>();
        return services;
    }

    public static Task InitializeOwnedDatabaseAsync<T>(this IServiceProvider services, CancellationToken ct = default) where T : DbContext =>
        ActivatorUtilities.CreateInstance<OwnedDatabaseStartup<T>>(services).StartAsync(ct);
}

public sealed class OwnedDatabaseStartup<T>(IConfiguration configuration, Func<DbContextOptions<T>, T> create,
    IServiceScopeFactory scopes) : IHostedService where T : DbContext
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (!configuration.GetValue("Database:AutoMigrate", true)) return;
        await OwnedDatabase.InitializeAsync(configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("DefaultConnection is required."),
            configuration.GetConnectionString("DatabaseAdmin"), create, ct);
        using var scope = scopes.CreateScope();
        if (scope.ServiceProvider.GetService<TenantSchemaSettings>()?.Mode == TenantStorageMode.Isolated)
        {
            var registry = scope.ServiceProvider.GetRequiredService<TenantSchemaRegistry>();
            var provisioner = scope.ServiceProvider.GetRequiredService<TenantSchemaProvisioner>();
            foreach (var tenant in await registry.ReadyTenantsAsync(ct)) await provisioner.EnsureAsync(tenant, ct);
        }
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
