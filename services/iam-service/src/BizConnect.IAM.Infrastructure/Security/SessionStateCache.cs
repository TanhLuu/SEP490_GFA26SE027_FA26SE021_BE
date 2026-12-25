using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.Caching;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BizConnect.IAM.Infrastructure.Security;

/// <summary>A session's last validated state, as written to Redis: valid only under the generation it was read with.</summary>
public sealed record CachedSession(Guid AccountId, Guid Stamp, DateTimeOffset IdleExpiresAt, DateTimeOffset AbsoluteExpiresAt,
    DateTimeOffset LastSeenAt, bool MfaVerified);

/// <summary>Session validation state in Redis (PostgreSQL stays the source of truth).
/// A cached entry counts only while the global generation it was cached under is current. Every write to the tables a
/// validation reads (account, credential, security stamp, session, device) replaces the generation before and after it
/// commits (<see cref="SessionStateInvalidation"/>), so a revocation takes effect on the next request. Redis unavailable:
/// every request validates against PostgreSQL as before, and a write it did not receive replaces the generation before
/// any cached entry is trusted again.</summary>
public sealed class SessionStateCache(RedisRuntime redis, IConfiguration config, ILogger<SessionStateCache> logger)
{
    private const string Generation = "iam-session:generation";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly AsyncLocal<bool> activityOnly = new();
    // Writes seen vs. writes covered by a generation Redis received. Starts uncovered: a previous process may have
    // stopped between a commit and its invalidation.
    private long writes = 1, covered;
    private readonly TimeSpan lifetime = TimeSpan.FromSeconds(Math.Clamp(config.GetValue("Redis:Sessions:Seconds", 30), 1, 300));

    public bool Enabled => redis.SessionsEnabled;

    /// <summary>Validation's own activity writes (last seen, idle expiry) do not change any session's validity.</summary>
    public static bool ActivityOnly => activityOnly.Value;
    public static IDisposable ActivityScope() { activityOnly.Value = true; return new Reset(); }
    private sealed class Reset : IDisposable { public void Dispose() => activityOnly.Value = false; }

    private static string Key(Guid session) => "iam-session:" + session.ToString("N");

    /// <summary>The cached state (null when absent or stale) and the current generation (null when Redis is unavailable).</summary>
    public async Task<(CachedSession? Session, string? Generation)> ReadAsync(Guid session, CancellationToken ct)
    {
        if (!Enabled) return (null, null);
        // Compared before reading, so an entry read before another request catches up is not trusted either.
        var missed = Interlocked.Read(ref writes) != Interlocked.Read(ref covered);
        var values = await redis.StateGetAsync([Key(session), Generation], ct);
        if (values is null) return (null, null);
        var generation = values[1];
        if (generation is null || missed)
        {
            // First use, a lost generation, or a write Redis missed: start a new one; nothing cached before it is trusted.
            if (!await RotateAsync(ct)) return (null, null);
            return (null, (await redis.StateGetAsync([Generation], ct))?[0]);
        }
        if (values[0] is not { } raw) return (null, generation);
        try
        {
            var entry = JsonSerializer.Deserialize<Entry>(raw, Json);
            return entry is not null && entry.Generation == generation ? (entry.Session, generation) : (null, generation);
        }
        catch (JsonException) { return (null, generation); }
    }

    public Task RememberAsync(Guid session, CachedSession state, string generation, DateTimeOffset now, CancellationToken ct)
    {
        var ttl = new[] { lifetime, state.IdleExpiresAt - now, state.AbsoluteExpiresAt - now }.Min();
        return redis.StateSetAsync(Key(session), JsonSerializer.Serialize(new Entry(generation, state), Json), ttl, ct);
    }

    public async Task InvalidateAsync(CancellationToken ct)
    {
        if (!Enabled) return;
        Interlocked.Increment(ref writes);
        if (!await RotateAsync(ct))
            logger.LogWarning("Session cache invalidation did not reach Redis; cached sessions are ignored until it does.");
    }

    private async Task<bool> RotateAsync(CancellationToken ct)
    {
        var target = Interlocked.Read(ref writes);
        if (!await redis.StateBumpAsync(Generation, ct)) return false;
        long seen;
        while ((seen = Interlocked.Read(ref covered)) < target && Interlocked.CompareExchange(ref covered, target, seen) != seen) { }
        return true;
    }

    private sealed record Entry(string Generation, CachedSession Session);
}

/// <summary>Replaces the session cache generation around every UPDATE/DELETE of the tables session validation reads,
/// whatever issued it (SaveChanges, ExecuteUpdate/Delete, raw SQL): before the command and after it, and again after the
/// commit of a transaction that contained one. Validation's own activity updates are excluded.</summary>
public sealed class SessionStateInvalidation(SessionStateCache cache) : DbCommandInterceptor, IDbTransactionInterceptor
{
    private static readonly Regex Write = new(
        @"\b(?:UPDATE|DELETE\s+FROM)\s+(?:""?public""?\.)?""?(?:account|account_security_state|password_credential|session|device)""?(?:\s|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private readonly ConditionalWeakTable<DbTransaction, object> pending = new();

    /// <summary>Whether this SQL changes a table that session validation reads (UPDATE or DELETE).</summary>
    public static bool ChangesSessionValidity(string sql) => Write.IsMatch(sql);

    private bool Relevant(DbCommand command) => cache.Enabled && !SessionStateCache.ActivityOnly && ChangesSessionValidity(command.CommandText);

    private async Task BeforeAsync(DbCommand command, CancellationToken ct)
    {
        if (!Relevant(command)) return;
        if (command.Transaction is { } transaction) pending.AddOrUpdate(transaction, this);
        await cache.InvalidateAsync(ct);
    }

    private Task AfterAsync(DbCommand command, CancellationToken ct) => Relevant(command) ? cache.InvalidateAsync(ct) : Task.CompletedTask;

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<int> result, CancellationToken ct = default)
    { await BeforeAsync(command, ct); return result; }

    public override async ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result,
        CancellationToken ct = default)
    { await AfterAsync(command, ct); return result; }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    { await BeforeAsync(command, ct); return result; }

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        DbDataReader result, CancellationToken ct = default)
    { await AfterAsync(command, ct); return result; }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    { BeforeAsync(command, default).GetAwaiter().GetResult(); return result; }

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    { AfterAsync(command, default).GetAwaiter().GetResult(); return result; }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    { BeforeAsync(command, default).GetAwaiter().GetResult(); return result; }

    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    { AfterAsync(command, default).GetAwaiter().GetResult(); return result; }

    public async Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken ct = default)
    {
        if (pending.TryGetValue(transaction, out _)) { pending.Remove(transaction); await cache.InvalidateAsync(ct); }
    }

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) =>
        TransactionCommittedAsync(transaction, eventData).GetAwaiter().GetResult();

    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) => pending.Remove(transaction);

    public Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken ct = default)
    { pending.Remove(transaction); return Task.CompletedTask; }
}
