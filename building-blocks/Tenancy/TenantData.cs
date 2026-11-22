using System.Data.Common;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace BizConnect.Tenancy;

/// <summary>Whose data the current flow may touch. Either one association, or the whole service (workers, platform
/// administration, requests outside any association route). Set by the HTTP pipeline or explicitly by background work.</summary>
public sealed record TenantDataScope(Guid? TenantId, bool System)
{
    public static readonly TenantDataScope SystemWide = new(null, true);
    public static TenantDataScope ForTenant(Guid tenantId) =>
        tenantId == Guid.Empty ? throw new ArgumentException("A tenant is required.", nameof(tenantId)) : new(tenantId, false);
}

/// <summary>Ambient data scope. It flows into child service scopes and awaited calls of the same logical operation,
/// so a handler started by a worker for association A keeps A's scope.</summary>
public static class TenantData
{
    private static readonly AsyncLocal<TenantDataScope?> CurrentScope = new();

    /// <summary>The active scope; without one, the flow is treated as service-wide (the behaviour before tenancy).</summary>
    public static TenantDataScope Current => CurrentScope.Value ?? TenantDataScope.SystemWide;

    public static IDisposable Enter(TenantDataScope scope)
    {
        var previous = CurrentScope.Value;
        CurrentScope.Value = scope;
        return new Restore(previous);
    }

    public static IDisposable ForTenant(Guid tenantId) => Enter(TenantDataScope.ForTenant(tenantId));
    public static IDisposable ForSystem() => Enter(TenantDataScope.SystemWide);

    /// <summary>Processes an integration message in the association named by its JSON payload (<c>tenantId</c> or
    /// <c>TenantId</c>); platform-level messages without one keep the current scope.</summary>
    public static IDisposable ForMessage(string? payload) => ForTenantOrCurrent(MessageTenant(payload));

    /// <summary>Enters the association when known; otherwise keeps the current scope (still disposable).</summary>
    public static IDisposable ForTenantOrCurrent(Guid? tenantId) =>
        tenantId is { } tenant ? ForTenant(tenant) : new Restore(CurrentScope.Value);

    public static Guid? MessageTenant(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return null;
        try
        {
            using var json = System.Text.Json.JsonDocument.Parse(payload);
            if (json.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object)
                foreach (var name in new[] { "tenantId", "TenantId" })
                    if (json.RootElement.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String
                        && value.TryGetGuid(out var tenant) && tenant != Guid.Empty)
                        return tenant;
        }
        catch (System.Text.Json.JsonException) { }
        return null;
    }

    private sealed class Restore(TenantDataScope? previous) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            CurrentScope.Value = previous;
        }
    }
}

/// <summary>Optional per-service mapping of a scope to a PostgreSQL search_path (schema-per-association storage).
/// Returning null keeps the server default.</summary>
public interface ITenantSearchPath
{
    string? Resolve(TenantDataScope scope);
    ValueTask<string?> ResolveAsync(TenantDataScope scope, CancellationToken ct);
}

/// <summary>Writes the scope into the PostgreSQL session: <c>app.tenant_id</c> and <c>app.tenant_scope</c> (read by
/// row-level security policies) and, when the service stores associations in their own schema, <c>search_path</c>.
/// Applied on every physical open and re-applied before a command if the ambient scope changed on an open connection,
/// so pooled connections never carry another association's settings.</summary>
public sealed class TenantSessionInterceptor(ITenantSearchPath? searchPath = null) : DbConnectionInterceptor
{
    private static readonly ConditionalWeakTable<DbConnection, TenantDataScope> Applied = new();

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) =>
        Apply(connection, TenantData.Current, searchPath?.Resolve(TenantData.Current));

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken ct = default)
    {
        var scope = TenantData.Current;
        await ApplyAsync(connection, scope, searchPath is null ? null : await searchPath.ResolveAsync(scope, ct), ct);
    }

    internal void EnsureCurrent(DbConnection connection)
    {
        var scope = TenantData.Current;
        if (connection.State == System.Data.ConnectionState.Open && (!Applied.TryGetValue(connection, out var applied) || applied != scope))
            Apply(connection, scope, searchPath?.Resolve(scope));
    }

    internal async ValueTask EnsureCurrentAsync(DbConnection connection, CancellationToken ct)
    {
        var scope = TenantData.Current;
        if (connection.State == System.Data.ConnectionState.Open && (!Applied.TryGetValue(connection, out var applied) || applied != scope))
            await ApplyAsync(connection, scope, searchPath is null ? null : await searchPath.ResolveAsync(scope, ct), ct);
    }

    private static void Apply(DbConnection connection, TenantDataScope scope, string? path)
    {
        if (connection is not NpgsqlConnection npgsql) return;
        using var command = Command(npgsql, scope, path);
        command.ExecuteNonQuery();
        Applied.AddOrUpdate(connection, scope);
    }

    private static async Task ApplyAsync(DbConnection connection, TenantDataScope scope, string? path, CancellationToken ct)
    {
        if (connection is not NpgsqlConnection npgsql) return;
        await using var command = Command(npgsql, scope, path);
        await command.ExecuteNonQueryAsync(ct);
        Applied.AddOrUpdate(connection, scope);
    }

    private static NpgsqlCommand Command(NpgsqlConnection connection, TenantDataScope scope, string? path)
    {
        // Session level (not LOCAL): EF opens connections outside transactions. Every open overwrites all values.
        var command = new NpgsqlCommand("SELECT set_config('app.tenant_id', $1, false), set_config('app.tenant_scope', $2, false)"
            + (path is null ? "" : ", set_config('search_path', $3, false)"), connection);
        command.Parameters.Add(new NpgsqlParameter { Value = scope.TenantId?.ToString("D") ?? "" });
        command.Parameters.Add(new NpgsqlParameter { Value = scope.System ? "system" : "tenant" });
        if (path is not null) command.Parameters.Add(new NpgsqlParameter { Value = path });
        return command;
    }
}

/// <summary>Guards long-lived open connections (explicit transactions) whose ambient scope changed after opening.</summary>
public sealed class TenantCommandGuard(TenantSessionInterceptor session) : DbCommandInterceptor
{
    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    { session.EnsureCurrent(command.Connection!); return result; }
    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    { session.EnsureCurrent(command.Connection!); return result; }
    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    { session.EnsureCurrent(command.Connection!); return result; }
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    { await session.EnsureCurrentAsync(command.Connection!, ct); return result; }
    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<int> result, CancellationToken ct = default)
    { await session.EnsureCurrentAsync(command.Connection!, ct); return result; }
    public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<object> result, CancellationToken ct = default)
    { await session.EnsureCurrentAsync(command.Connection!, ct); return result; }
}

public static class TenantSessionOptions
{
    /// <summary>Registers the session interceptors once per process. A service storing associations in their own
    /// schema registers its <see cref="ITenantSearchPath"/> before calling this.</summary>
    public static IServiceCollection AddTenantSession(this IServiceCollection services)
    {
        services.TryAddSingleton(sp => new TenantSessionInterceptor(sp.GetService<ITenantSearchPath>()));
        services.TryAddSingleton(sp => new TenantCommandGuard(sp.GetRequiredService<TenantSessionInterceptor>()));
        return services;
    }

    /// <summary>Adds the tenant session interceptors. Non-PostgreSQL providers (SQLite tests) are left untouched.</summary>
    public static DbContextOptionsBuilder UseTenantSession(this DbContextOptionsBuilder options, IServiceProvider services) =>
        options.AddInterceptors(services.GetRequiredService<TenantSessionInterceptor>(), services.GetRequiredService<TenantCommandGuard>());
}
