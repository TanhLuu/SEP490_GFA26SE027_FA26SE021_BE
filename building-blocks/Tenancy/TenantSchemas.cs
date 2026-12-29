using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace BizConnect.Tenancy;

/// <summary>The association's schema is not ready (being provisioned, failed or missing). Never served from another schema.</summary>
public sealed class TenantStorageUnavailableException(Guid tenantId) : Exception("Association storage is not ready.")
{
    public Guid TenantId { get; } = tenantId;

    /// <summary>Raised while EF opens a connection, so it may arrive wrapped by the provider.</summary>
    public static bool IsCause(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
            if (exception is TenantStorageUnavailableException) return true;
        return false;
    }
}

/// <summary>Public holds only what every association shares (catalogs, registries, integration messages). Each
/// association's own data lives in its schema <c>t_&lt;tenant id&gt;</c>, created when the association is provisioned.</summary>
public static partial class TenantSchemaNames
{
    /// <summary>Derived only from the tenant id, never from names or input: 34 characters of [t_0-9a-f].</summary>
    public static string For(Guid tenantId) =>
        tenantId == Guid.Empty ? throw new ArgumentException("A tenant is required.", nameof(tenantId)) : "t_" + tenantId.ToString("N");

    public static string Quote(string schema) =>
        SchemaPattern().IsMatch(schema) ? "\"" + schema + "\"" : throw new ArgumentException("Invalid tenant schema.", nameof(schema));

    internal static string Registry(string table) =>
        RegistryPattern().IsMatch(table) ? table : throw new ArgumentException("Invalid registry table.", nameof(table));

    [GeneratedRegex("^t_[0-9a-f]{32}$")]
    private static partial Regex SchemaPattern();

    [GeneratedRegex("^public\\.[a-z][a-z0-9_]{0,62}$")]
    private static partial Regex RegistryPattern();
}

/// <summary>Which associations have a READY schema. Implemented by <see cref="TenantSchemaRegistry"/>.</summary>
public interface ITenantSchemaLookup
{
    string? ReadySchema(Guid tenantId);
    ValueTask<string?> ReadySchemaAsync(Guid tenantId, CancellationToken ct);
    Task<IReadOnlyList<Guid>> ReadyTenantsAsync(CancellationToken ct);
    /// <summary>Only the READY associations that <paramref name="index"/> lists for any of <paramref name="keys"/>.</summary>
    Task<IReadOnlyList<Guid>> ReadyTenantsAsync(TenantIndex index, IReadOnlyCollection<Guid> keys, CancellationToken ct);
}

/// <summary>A shared table naming the associations that hold rows of one company or one account, so that a read
/// spanning associations visits those schemas instead of every schema. Triggers in each association schema fill it in
/// the transaction that adds the rows, whoever writes them. An entry may outlive its rows: the visit then finds none.</summary>
/// <param name="Name">The table in <c>public</c>.</param>
/// <param name="KeyColumn">The indexed column; it has the same name in the association tables.</param>
public sealed record TenantIndex(string Name, string KeyColumn)
{
    public string Table { get; } = TenantSchemaNames.Registry("public." + Name);

    /// <summary>For the service's shared migrations.</summary>
    public string CreateSql => $$"""
        CREATE TABLE {{Table}} ({{KeyColumn}} uuid NOT NULL, tenant_id uuid NOT NULL, PRIMARY KEY ({{KeyColumn}}, tenant_id));
        ALTER TABLE {{Table}} ENABLE ROW LEVEL SECURITY;
        ALTER TABLE {{Table}} FORCE ROW LEVEL SECURITY;
        CREATE POLICY bizconnect_tenant_isolation ON {{Table}}
            USING (coalesce(current_setting('app.tenant_scope',true),'') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id',true),'')::uuid)
            WITH CHECK (coalesce(current_setting('app.tenant_scope',true),'') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id',true),'')::uuid);
        CREATE FUNCTION {{Table}}_add() RETURNS trigger LANGUAGE plpgsql AS $index$ BEGIN
            -- The schema is t_<tenant id>. Sorted, so that concurrent writers take the keys in one order.
            INSERT INTO {{Table}} ({{KeyColumn}}, tenant_id)
            SELECT DISTINCT {{KeyColumn}}, substr(TG_TABLE_SCHEMA, 3)::uuid FROM added ORDER BY 1 ON CONFLICT DO NOTHING;
            RETURN NULL;
        END $index$;
        """;

    public string DropSql => $"DROP FUNCTION {Table}_add(); DROP TABLE {Table};";

    /// <summary>For an association's migrations, where the tables are on the search path: keeps the index current
    /// from now on and adds the rows that already exist.</summary>
    public string AttachSql(params string[] tables) => string.Concat(tables.Select(table => $"""
        CREATE TRIGGER {Name}_add AFTER INSERT ON "{table}" REFERENCING NEW TABLE AS added
            FOR EACH STATEMENT EXECUTE FUNCTION {Table}_add();
        INSERT INTO {Table} ({KeyColumn}, tenant_id)
            SELECT DISTINCT {KeyColumn}, substr(current_schema(), 3)::uuid FROM "{table}" ORDER BY 1 ON CONFLICT DO NOTHING;

        """));

    public string DetachSql(params string[] tables) =>
        string.Concat(tables.Select(table => $"DROP TRIGGER {Name}_add ON \"{table}\";\n"));
}

public sealed record TenantSchemaState(Guid TenantId, string SchemaName, string Status, int AppliedMigrations,
    string? FailureCode);

/// <summary>Reads the service's registry table (<c>public.&lt;name&gt;</c>) on its own small pool, outside EF and the
/// tenant session, so it can run while EF opens a connection.</summary>
public sealed class TenantSchemaRegistry(NpgsqlDataSource data, TimeProvider clock, string table) : ITenantSchemaLookup
{
    private static readonly TimeSpan ReadyLifetime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MissLifetime = TimeSpan.FromSeconds(2);
    private readonly ConcurrentDictionary<Guid, (string? Schema, DateTimeOffset Expires)> _cache = new();
    private readonly string _table = TenantSchemaNames.Registry(table);

    public NpgsqlDataSource Data => data;

    public static TenantSchemaRegistry Create(string connectionString, TimeProvider clock, string table, string applicationName) =>
        new(NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connectionString)
            { MaxPoolSize = 4, ApplicationName = applicationName }.ConnectionString), clock, table);

    public string? ReadySchema(Guid tenantId)
    {
        if (TryCached(tenantId, out var cached)) return cached;
        using var connection = data.OpenConnection();
        using var command = ReadyCommand(connection, tenantId);
        return Remember(tenantId, command.ExecuteScalar() as string);
    }

    public async ValueTask<string?> ReadySchemaAsync(Guid tenantId, CancellationToken ct)
    {
        if (TryCached(tenantId, out var cached)) return cached;
        await using var connection = await data.OpenConnectionAsync(ct);
        await using var command = ReadyCommand(connection, tenantId);
        return Remember(tenantId, await command.ExecuteScalarAsync(ct) as string);
    }

    public async Task<IReadOnlyList<Guid>> ReadyTenantsAsync(CancellationToken ct)
    {
        await using var connection = await data.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand($"SELECT tenant_id FROM {_table} WHERE status = 'READY' ORDER BY tenant_id", connection);
        return await TenantsAsync(command, ct);
    }

    public async Task<IReadOnlyList<Guid>> ReadyTenantsAsync(TenantIndex index, IReadOnlyCollection<Guid> keys, CancellationToken ct)
    {
        if (keys.Count == 0) return [];
        await using var connection = await data.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand($"""
            SELECT tenant_id FROM {_table} WHERE status = 'READY'
                AND tenant_id IN (SELECT tenant_id FROM {index.Table} WHERE {index.KeyColumn} = ANY($1)) ORDER BY tenant_id
            """, connection) { Parameters = { new() { Value = keys.ToArray() } } };
        return await TenantsAsync(command, ct);
    }

    private static async Task<IReadOnlyList<Guid>> TenantsAsync(NpgsqlCommand command, CancellationToken ct)
    {
        var tenants = new List<Guid>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) tenants.Add(reader.GetGuid(0));
        return tenants;
    }

    public async Task<TenantSchemaState?> FindAsync(Guid tenantId, CancellationToken ct)
    {
        await using var connection = await data.OpenConnectionAsync(ct);
        return await FindAsync(connection, tenantId, ct);
    }

    public async Task<IReadOnlyList<TenantSchemaState>> ListAsync(CancellationToken ct)
    {
        await using var connection = await data.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand($"""
            SELECT tenant_id, schema_name, status, applied_migrations, failure_code
            FROM {_table} ORDER BY tenant_id
            """, connection);
        var states = new List<TenantSchemaState>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) states.Add(Read(reader));
        return states;
    }

    internal async Task<TenantSchemaState?> FindAsync(NpgsqlConnection connection, Guid tenantId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT tenant_id, schema_name, status, applied_migrations, failure_code
            FROM {_table} WHERE tenant_id = $1
            """, connection) { Parameters = { new() { Value = tenantId } } };
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    internal async Task SetAsync(NpgsqlConnection connection, Guid tenantId, string status, int applied, string? failure, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            INSERT INTO {_table} (tenant_id, schema_name, status, applied_migrations, failure_code)
            VALUES ($1, $2, $3, $4, $5)
            ON CONFLICT (tenant_id) DO UPDATE SET status = EXCLUDED.status, applied_migrations = EXCLUDED.applied_migrations,
                failure_code = EXCLUDED.failure_code
            """, connection)
        {
            Parameters =
            {
                new() { Value = tenantId }, new() { Value = TenantSchemaNames.For(tenantId) }, new() { Value = status },
                new() { Value = applied }, new() { Value = (object?)failure ?? DBNull.Value }
            }
        };
        await command.ExecuteNonQueryAsync(ct);
        Invalidate(tenantId);
    }

    public void Invalidate(Guid tenantId) => _cache.TryRemove(tenantId, out _);

    private static TenantSchemaState Read(NpgsqlDataReader reader) => new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
        reader.GetInt32(3), reader.IsDBNull(4) ? null : reader.GetString(4));

    private NpgsqlCommand ReadyCommand(NpgsqlConnection connection, Guid tenantId) =>
        new($"SELECT schema_name FROM {_table} WHERE tenant_id = $1 AND status = 'READY'", connection)
        { Parameters = { new() { Value = tenantId } } };

    private bool TryCached(Guid tenantId, out string? schema)
    {
        schema = null;
        if (!_cache.TryGetValue(tenantId, out var entry) || entry.Expires <= clock.GetUtcNow()) return false;
        schema = entry.Schema;
        return true;
    }

    private string? Remember(Guid tenantId, string? schema)
    {
        _cache[tenantId] = (schema, clock.GetUtcNow() + (schema is null ? MissLifetime : ReadyLifetime));
        return schema;
    }
}

/// <summary>Maps the data scope to the session search_path. An association reads and writes only its own schema; public
/// is not on its path, so a missing table fails instead of reaching shared rows. Service-wide work uses
/// <paramref name="systemPath"/>: <c>public</c> when it holds the service's shared tables, or <c>pg_catalog</c> when
/// shared tables are schema-qualified, so association tables are unreachable without a scope.</summary>
public sealed class SchemaTenantSearchPath(ITenantSchemaLookup registry, string systemPath) : ITenantSearchPath
{
    public string? Resolve(TenantDataScope scope) =>
        scope.TenantId is { } tenant ? TenantSchemaNames.Quote(registry.ReadySchema(tenant) ?? throw new TenantStorageUnavailableException(tenant))
        : systemPath;

    public async ValueTask<string?> ResolveAsync(TenantDataScope scope, CancellationToken ct) =>
        scope.TenantId is { } tenant ? TenantSchemaNames.Quote(await registry.ReadySchemaAsync(tenant, ct) ?? throw new TenantStorageUnavailableException(tenant))
        : systemPath;
}

/// <summary>Background work over association data: one pass per READY association inside its scope; a failing
/// association does not stop the others.</summary>
public sealed class TenantWorkScopes(ITenantSchemaLookup registry)
{
    public async Task<IReadOnlyList<TenantDataScope>> ScopesAsync(CancellationToken ct) =>
        (await registry.ReadyTenantsAsync(ct)).Select(TenantDataScope.ForTenant).ToArray();

    public async Task ForEachAsync(Func<CancellationToken, Task> work, Action onFailure, CancellationToken ct)
    {
        foreach (var scope in await ScopesAsync(ct))
        {
            try
            {
                using (TenantData.Enter(scope)) await work(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception) { onFailure(); }
        }
    }
}

/// <summary>Reads that legitimately span associations (one company's memberships everywhere) and resources reached
/// without an association in the route: once per READY association schema, or only per association that a
/// <see cref="TenantIndex"/> lists when the company or account is known.</summary>
public sealed class TenantFanOut(ITenantSchemaLookup registry)
{
    public Task<IReadOnlyList<Guid>> ReadyTenantsAsync(CancellationToken ct) => registry.ReadyTenantsAsync(ct);
    public Task<IReadOnlyList<Guid>> ReadyTenantsAsync(TenantIndex index, IReadOnlyCollection<Guid> keys, CancellationToken ct) =>
        registry.ReadyTenantsAsync(index, keys, ct);

    public async Task<List<T>> CollectAsync<T>(Func<CancellationToken, Task<IEnumerable<T>>> query, CancellationToken ct) =>
        await CollectAsync(await registry.ReadyTenantsAsync(ct), query, ct);

    public async Task<List<T>> CollectAsync<T>(IReadOnlyList<Guid> tenants, Func<CancellationToken, Task<IEnumerable<T>>> query, CancellationToken ct)
    {
        var results = new List<T>();
        foreach (var tenant in tenants)
            using (TenantData.ForTenant(tenant)) results.AddRange(await query(ct));
        return results;
    }

    /// <summary>The association whose schema holds the resource, or null when none does.</summary>
    public async Task<Guid?> LocateAsync(Func<CancellationToken, Task<bool>> exists, CancellationToken ct)
    {
        foreach (var tenant in await registry.ReadyTenantsAsync(ct))
            using (TenantData.ForTenant(tenant))
                if (await exists(ct)) return tenant;
        return null;
    }

    /// <summary>The association an integration message belongs to: the one named in its payload, otherwise (older
    /// messages) the one whose schema holds the resource. Callers enter it with
    /// <see cref="TenantData.ForTenantOrCurrent"/>: an async method cannot set the caller's ambient scope.</summary>
    public async Task<Guid?> MessageTenantAsync(string? payload, Func<CancellationToken, Task<bool>> exists, CancellationToken ct) =>
        TenantData.MessageTenant(payload) ?? (TenantData.Current.TenantId is null ? await LocateAsync(exists, ct) : null);
}

public static class TenantSchemaHealth
{
    /// <summary>A readiness failure reason when a READY association schema misses a migration of this build (its
    /// requests would fail); null when healthy.</summary>
    public static async Task<string?> BehindAsync(TenantSchemaRegistry registry, TenantSchemaProvisioner provisioner, CancellationToken ct)
    {
        var known = provisioner.KnownMigrations();
        return (await registry.ListAsync(ct)).Any(s => s.Status == "READY" && s.AppliedMigrations < known)
            ? "An association schema needs 'tenant-schemas upgrade'." : null;
    }
}

/// <summary>Creates an association's schema and applies the service's association migrations to it. Idempotent and
/// serialized per association by an advisory lock; an already READY schema is upgraded in place, never recreated.</summary>
/// <param name="migrationContext">Creates the DbContext whose migrations build an association schema, for a connection
/// string whose search_path is that schema and with the history table pinned to it (see <see cref="Options{T}"/>).</param>
public sealed class TenantSchemaProvisioner(string connectionString, TenantSchemaRegistry registry,
    Func<string, string, DbContext> migrationContext, string lockName,
    Func<DbContext, string, CancellationToken, Task>? initializeFresh = null)
{
    public static DbContextOptions<T> Options<T>(string connection, string schema) where T : DbContext =>
        new DbContextOptionsBuilder<T>()
            .UseNpgsql(connection, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", schema))
            // One internal service provider per association schema is expected here (provisioning only).
            .ConfigureWarnings(w => w.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning))
            .Options;

    public int KnownMigrations()
    {
        using var db = migrationContext("Host=127.0.0.1", TenantSchemaNames.For(new Guid("00000000-0000-0000-0000-000000000001")));
        return db.Database.GetMigrations().Count();
    }

    public async Task<TenantSchemaState> EnsureAsync(Guid tenantId, CancellationToken ct, Func<NpgsqlConnection, string, Task>? beforeReady = null)
    {
        var schema = TenantSchemaNames.For(tenantId);
        await using var control = await registry.Data.OpenConnectionAsync(ct);
        await Execute(control, "SELECT pg_advisory_lock(hashtextextended($1, 0))", ct, lockName + ":" + schema);
        try
        {
            var existing = await registry.FindAsync(control, tenantId, ct);
            var wasReady = existing?.Status == "READY";
            if (!wasReady) await registry.SetAsync(control, tenantId, "PROVISIONING", existing?.AppliedMigrations ?? 0, null, ct);
            try
            {
                var applied = await MigrateAsync(schema, ct);
                if (!wasReady && beforeReady is not null)
                {
                    // Data copied into the schema and the READY switch commit together, or neither does.
                    await using var transaction = await control.BeginTransactionAsync(ct);
                    await beforeReady(control, schema);
                    await registry.SetAsync(control, tenantId, "READY", applied, null, ct);
                    await transaction.CommitAsync(ct);
                }
                else await registry.SetAsync(control, tenantId, "READY", applied, null, ct);
            }
            catch (Exception error) when (!wasReady && error is not OperationCanceledException)
            {
                await registry.SetAsync(control, tenantId, "FAILED", existing?.AppliedMigrations ?? 0,
                    error is NpgsqlException ? "TENANT_SCHEMA_DATABASE_ERROR" : "TENANT_SCHEMA_MIGRATION_FAILED", CancellationToken.None);
                throw;
            }
            return (await registry.FindAsync(control, tenantId, ct))!;
        }
        finally
        {
            await Execute(control, "SELECT pg_advisory_unlock(hashtextextended($1, 0))", CancellationToken.None, lockName + ":" + schema);
        }
    }

    private async Task<int> MigrateAsync(string schema, CancellationToken ct)
    {
        // Unqualified DDL lands in the first schema on the path; the history table is pinned to the same schema.
        // Each search path is a distinct Npgsql pool. Migration connections are short-lived;
        // do not retain an idle connection for every association during startup.
        var connection = new NpgsqlConnectionStringBuilder(connectionString) { SearchPath = schema, Pooling = false }.ConnectionString;
        await using var db = migrationContext(connection, schema);
        // PostgreSQL identifiers cannot be parameters; Quote accepts only generated tenant schema names.
        var quotedSchema = TenantSchemaNames.Quote(schema);
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "CREATE SCHEMA IF NOT EXISTS " + quotedSchema;
            await command.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
        if (initializeFresh is not null && !(await db.Database.GetAppliedMigrationsAsync(ct)).Any())
            await initializeFresh(db, schema, ct);
        else
            await db.Database.MigrateAsync(ct);
        var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).Count();
        if (applied != db.Database.GetMigrations().Count()) throw new InvalidOperationException("Tenant schema migrations are incomplete.");
        return applied;
    }

    private static async Task Execute(NpgsqlConnection connection, string sql, CancellationToken ct, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var value in values) command.Parameters.Add(new NpgsqlParameter { Value = value });
        await command.ExecuteNonQueryAsync(ct);
    }
}
