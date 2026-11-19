using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace BizConnect.Caching;

public sealed class RedisRuntime : IReadCache, IAsyncDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Meter Meter = new("BizConnect.Redis", "1.0");
    private static readonly Counter<long> Operations = Meter.CreateCounter<long>("bizconnect.redis.operations");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("bizconnect.redis.duration", "ms");
    private readonly IConfiguration config;
    private readonly ILogger<RedisRuntime> logger;
    private readonly Lazy<Task<ConnectionMultiplexer>>? cache;
    private readonly Lazy<Task<ConnectionMultiplexer>>? control;
    private long retryAfter; // 0 = healthy; otherwise the tick count before which Redis is not tried.
    private long writes, flushed; // committed writes recorded vs. writes covered by a generation rotation
    private readonly ConcurrentDictionary<string, Task<byte[]>> loads = new(StringComparer.Ordinal);
    public string Prefix { get; }
    public bool CacheEnabled { get; }
    public bool ControlEnabled { get; }
    public bool RateEnabled => config.GetValue("Redis:RateLimits:Enabled", false);
    public int TimeoutMilliseconds { get; }

    public RedisRuntime(IConfiguration config, IHostEnvironment environment, ILogger<RedisRuntime> logger)
    {
        this.config = config; this.logger = logger;
        var root = config["Redis:KeyPrefix"] ?? "bizconnect";
        if (!Regex.IsMatch(root, "^[A-Za-z0-9_-]{1,64}$")) throw new InvalidOperationException("Invalid Redis key prefix.");
        var service = Regex.Replace(environment.ApplicationName.ToLowerInvariant(), "[^a-z0-9_-]", "-");
        Prefix = $"{root}:{environment.EnvironmentName.ToLowerInvariant()}:{service}:v1";
        TimeoutMilliseconds = config.GetValue("Redis:TimeoutMilliseconds", 500);
        if (TimeoutMilliseconds is < 50 or > 3000) throw new InvalidOperationException("Invalid Redis operation timeout.");
        CacheEnabled = config.GetValue("Redis:Cache:Enabled", false);
        ControlEnabled = config.GetValue("Redis:Control:Enabled", false);
        if (CacheEnabled && !ControlEnabled) throw new InvalidOperationException("Redis cache requires the control connection for invalidation.");
        if (RateEnabled && !ControlEnabled) throw new InvalidOperationException("Distributed rate limits require Redis control.");
        cache = Connection("Cache", CacheEnabled, environment);
        control = Connection("Control", ControlEnabled, environment);
    }

    private Lazy<Task<ConnectionMultiplexer>>? Connection(string role, bool enabled, IHostEnvironment environment)
    {
        if (!enabled) return null;
        ConfigurationOptions options;
        try { options = ConfigurationOptions.Parse(config[$"Redis:{role}:Connection"] ?? ""); }
        catch (Exception e) when (e is ArgumentException or FormatException)
        { throw new InvalidOperationException("Invalid Redis connection configuration."); }
        if (options.EndPoints.Count == 0 || (environment.IsProduction() && !options.Ssl && !config.GetValue("Redis:AllowInsecure", false)))
            throw new InvalidOperationException("Configure Redis endpoints and production TLS or explicit private-network opt-in.");
        options.AbortOnConnectFail = false; options.ConnectTimeout = TimeoutMilliseconds;
        options.AsyncTimeout = TimeoutMilliseconds; options.SyncTimeout = TimeoutMilliseconds;
        options.ConnectRetry = 0;
        return new(() => ConnectionMultiplexer.ConnectAsync(options));
    }

    public static string Hash(object value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, Json))).ToLowerInvariant();
    /// <summary>After a failure Redis is skipped for 5 seconds; then exactly one caller probes it while the others
    /// keep using the authoritative source, so an outage does not make every request wait for a timeout.</summary>
    private bool CoolingDown
    {
        get
        {
            var until = Interlocked.Read(ref retryAfter);
            if (until == 0) return false;
            var now = Environment.TickCount64;
            if (now < until) return true;
            return Interlocked.CompareExchange(ref retryAfter, now + TimeoutMilliseconds * 2L, until) != until;
        }
    }
    private void Succeeded()
    {
        if (Interlocked.Read(ref retryAfter) != 0) Interlocked.Exchange(ref retryAfter, 0);
    }
    private void Failed(string operation)
    {
        Interlocked.Exchange(ref retryAfter, Environment.TickCount64 + 5000);
        Operations.Add(1, new("service", Prefix), new("operation", operation), new("outcome", "error"));
        logger.LogWarning("Redis operation unavailable. Operation={Operation} Fallback=authoritative-source", operation);
    }

    private async Task<IDatabase?> Database(Lazy<Task<ConnectionMultiplexer>>? connection, CancellationToken ct)
    {
        if (connection is null) return null;
        return (await connection.Value.WaitAsync(TimeSpan.FromMilliseconds(TimeoutMilliseconds * 2), ct)).GetDatabase();
    }

    private async Task<string> Epoch(IDatabase database, string scope)
    {
        const string script = "for i=1,2 do if redis.call('EXISTS',KEYS[i])==0 then redis.call('SET',KEYS[i],ARGV[i]) end end return {redis.call('GET',KEYS[1]),redis.call('GET',KEYS[2])}";
        var result = (RedisResult[])(await database.ScriptEvaluateAsync(script,
            [Prefix + ":generation:all", Prefix + ":generation:" + scope],
            [Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N")]))!;
        return Hash(new[] { (string?)result[0], (string?)result[1] });
    }

    public async Task<T> ReadAsync<T>(string scope, string feature, object identity, int defaultSeconds,
        Func<CancellationToken, Task<T>> source, CancellationToken ct)
    {
        if (!CacheEnabled) return await source(ct);
        var seconds = config.GetValue($"Redis:Cache:Durations:{feature}", defaultSeconds);
        if (seconds is < 0 or > 3600) throw new InvalidOperationException("Redis read-cache retention must be between 0 and 3600 seconds.");
        if (seconds == 0 || CoolingDown) return await Load(scope, feature, identity, source, ct);
        string? key = null;
        IDatabase? data = null;
        var started = Environment.TickCount64;
        try
        {
            var coordination = await Database(control, ct);
            // A write recorded while Redis was unreachable must rotate the generation before anything is served.
            await FlushInvalidationAsync(coordination!, ct);
            data = await Database(cache, ct);
            var epoch = await Epoch(coordination!, Hash(scope));
            key = $"{Prefix}:data:{Hash(scope)}:{epoch}:{Hash(feature)}:{Hash(identity)}";
            var payload = await data!.StringGetAsync(key).WaitAsync(ct);
            Succeeded();
            if (payload.HasValue && payload.Length() <= 1048576)
            {
                try
                {
                    var value = JsonSerializer.Deserialize<T>((byte[])payload!, Json);
                    if (value is not null)
                    {
                        Operations.Add(1, new("service", Prefix), new("operation", feature), new("outcome", "hit"));
                        return value;
                    }
                }
                catch (JsonException) { } // A corrupt entry is rebuilt from its source.
            }
            Operations.Add(1, new("service", Prefix), new("operation", feature), new("outcome", "miss"));
        }
        catch (Exception e) when (DependencyFailure(e, ct)) { Failed("read"); key = null; }
        finally { Duration.Record(Environment.TickCount64 - started, new("service", Prefix), new("operation", feature)); }
        var fresh = await Load(scope, feature, identity, source, ct); // Source errors are never swallowed as cache failures.
        if (key is not null && data is not null)
        {
            try
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(fresh, Json);
                if (bytes.Length <= 1048576)
                    await data.StringSetAsync(key, bytes, TimeSpan.FromSeconds(seconds)).WaitAsync(ct);
            }
            catch (Exception e) when (DependencyFailure(e, ct) || e is JsonException or NotSupportedException) { Failed("write"); }
        }
        return fresh;
    }

    /// <summary>Concurrent misses of the same entry share one source load in this process, so a cold or unreachable
    /// cache does not multiply database work. Followers get their own deserialized copy of the leader's result;
    /// if the leader fails or is cancelled they load independently.</summary>
    private async Task<T> Load<T>(string scope, string feature, object identity, Func<CancellationToken, Task<T>> source, CancellationToken ct)
    {
        var id = Hash(new object[] { scope, feature, identity });
        var mine = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var shared = loads.GetOrAdd(id, mine.Task);
        if (shared != mine.Task)
        {
            byte[] bytes;
            try { bytes = await shared.WaitAsync(ct); }
            catch (Exception) when (!ct.IsCancellationRequested) { return await source(ct); }
            Operations.Add(1, new("service", Prefix), new("operation", feature), new("outcome", "coalesced"));
            return JsonSerializer.Deserialize<T>(bytes, Json)!;
        }
        try
        {
            var value = await source(ct);
            byte[] bytes;
            try { bytes = JsonSerializer.SerializeToUtf8Bytes(value, Json); }
            catch (Exception e) when (e is JsonException or NotSupportedException) { mine.SetException(e); _ = mine.Task.Exception; return value; }
            mine.SetResult(bytes);
            return value;
        }
        catch (Exception e) when (!mine.Task.IsCompleted) { mine.SetException(e); _ = mine.Task.Exception; throw; }
        finally { loads.TryRemove(new KeyValuePair<string, Task<byte[]>>(id, mine.Task)); }
    }

    public async Task InvalidateAsync(CancellationToken ct = default)
    {
        if (!CacheEnabled) return;
        Interlocked.Increment(ref writes);
        await TryFlushAsync(ct);
    }

    /// <summary>Synchronous EF hooks: records the write without blocking the request thread. A read on this
    /// instance still sees the write, because reads rotate the generation first while writes are uncovered.</summary>
    public void MarkWritten()
    {
        if (!CacheEnabled) return;
        Interlocked.Increment(ref writes);
        _ = TryFlushAsync(CancellationToken.None).ContinueWith(t => _ = t.Exception, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }

    private async Task TryFlushAsync(CancellationToken ct)
    {
        if (CoolingDown) return; // Recorded; the first read after Redis recovers rotates the generation.
        try { await FlushInvalidationAsync((await Database(control, ct))!, ct); Succeeded(); }
        catch (Exception e) when (DependencyFailure(e, ct)) { Failed("invalidate"); }
    }

    /// <summary>Rotates the generation when committed writes are not yet covered. A write racing the rotation stays
    /// uncovered and is flushed by the next call.</summary>
    private async Task FlushInvalidationAsync(IDatabase coordination, CancellationToken ct)
    {
        var target = Interlocked.Read(ref writes);
        if (target == Interlocked.Read(ref flushed)) return;
        await coordination.StringSetAsync(Prefix + ":generation:all", Guid.NewGuid().ToString("N")).WaitAsync(ct);
        long seen;
        while ((seen = Interlocked.Read(ref flushed)) < target && Interlocked.CompareExchange(ref flushed, target, seen) != seen) { }
    }

    public async Task<(bool Available, long Count, long RetryMilliseconds)> IncrementAsync(string policy, string caller, int seconds, CancellationToken ct)
    {
        if (!ControlEnabled || CoolingDown) return (false, 0, 0);
        try
        {
            var database = await Database(control, ct);
            const string script = "local n=redis.call('INCR',KEYS[1]); if n==1 then redis.call('PEXPIRE',KEYS[1],ARGV[1]) end; return {n,redis.call('PTTL',KEYS[1])}";
            var result = (RedisResult[])(await database!.ScriptEvaluateAsync(script,
                [Prefix + ":rate:" + Hash(policy) + ":" + Hash(caller)], [checked(seconds * 1000)]).WaitAsync(ct))!;
            Succeeded();
            return (true, (long)result[0], Math.Max(1, (long)result[1]));
        }
        catch (Exception e) when (DependencyFailure(e, ct)) { Failed("rate-limit"); return (false, 0, 0); }
    }

    /// <summary>Short-lived, authoritative-source-backed state (IAM session validation) on the control connection.
    /// Enabled by <c>Redis:Sessions:Enabled</c>; every failure reports "unavailable" so callers use PostgreSQL.</summary>
    public bool SessionsEnabled => ControlEnabled && config.GetValue("Redis:Sessions:Enabled", false);

    /// <summary>The values of <paramref name="keys"/> (relative to this service's prefix), or null when unavailable.</summary>
    public async Task<string?[]?> StateGetAsync(IReadOnlyList<string> keys, CancellationToken ct)
    {
        if (!SessionsEnabled || CoolingDown) return null;
        try
        {
            var database = await Database(control, ct);
            var values = await database!.StringGetAsync(keys.Select(k => (RedisKey)(Prefix + ":state:" + k)).ToArray()).WaitAsync(ct);
            Succeeded();
            return values.Select(v => v.HasValue ? (string?)v.ToString() : null).ToArray();
        }
        catch (Exception e) when (DependencyFailure(e, ct)) { Failed("state-get"); return null; }
    }

    public async Task StateSetAsync(string key, string value, TimeSpan ttl, CancellationToken ct)
    {
        if (!SessionsEnabled || CoolingDown || ttl <= TimeSpan.Zero) return;
        try
        {
            var database = await Database(control, ct);
            await database!.StringSetAsync(Prefix + ":state:" + key, value, ttl).WaitAsync(ct);
            Succeeded();
        }
        catch (Exception e) when (DependencyFailure(e, ct)) { Failed("state-set"); }
    }

    /// <summary>Replaces a generation value so state cached under the old one is ignored. False when Redis was not reached.</summary>
    public async Task<bool> StateBumpAsync(string key, CancellationToken ct)
    {
        if (!SessionsEnabled) return true;
        try
        {
            var database = await Database(control, ct);
            await database!.StringSetAsync(Prefix + ":state:" + key, Guid.NewGuid().ToString("N")).WaitAsync(ct);
            Succeeded();
            return true;
        }
        catch (Exception e) when (DependencyFailure(e, ct)) { Failed("state-bump"); return false; }
    }

    /// <summary>A short-lived marker shared by every instance of this service (for example "AI Service paused") on the
    /// control connection; null when Redis control is off or unreachable, so callers keep their local view.</summary>
    public async Task<TimeSpan?> FlagRemainingAsync(string key, CancellationToken ct)
    {
        if (!ControlEnabled || CoolingDown) return null;
        try
        {
            var database = await Database(control, ct);
            var left = await database!.KeyTimeToLiveAsync(Prefix + ":flag:" + key).WaitAsync(ct);
            Succeeded();
            return left ?? TimeSpan.Zero;
        }
        catch (Exception e) when (DependencyFailure(e, ct)) { Failed("flag-get"); return null; }
    }

    public async Task FlagSetAsync(string key, TimeSpan ttl, CancellationToken ct)
    {
        if (!ControlEnabled || CoolingDown || ttl <= TimeSpan.Zero) return;
        try
        {
            var database = await Database(control, ct);
            await database!.StringSetAsync(Prefix + ":flag:" + key, "1", ttl).WaitAsync(ct);
            Succeeded();
        }
        catch (Exception e) when (DependencyFailure(e, ct)) { Failed("flag-set"); }
    }

    public async Task FlagClearAsync(string key, CancellationToken ct)
    {
        if (!ControlEnabled || CoolingDown) return;
        try
        {
            var database = await Database(control, ct);
            await database!.KeyDeleteAsync(Prefix + ":flag:" + key).WaitAsync(ct);
            Succeeded();
        }
        catch (Exception e) when (DependencyFailure(e, ct)) { Failed("flag-clear"); }
    }

    private static bool DependencyFailure(Exception e, CancellationToken ct) =>
        e is RedisException or TimeoutException or IOException || e is OperationCanceledException && !ct.IsCancellationRequested;

    public async ValueTask DisposeAsync()
    {
        foreach (var connection in new[] { cache, control })
            if (connection is { IsValueCreated: true })
            {
                try { (await connection.Value).Dispose(); }
                catch (Exception e) when (e is RedisException or IOException or TimeoutException) { }
            }
    }
}

public static class RedisInfrastructure
{
    public static IServiceCollection AddBizConnectRedis(this IServiceCollection services)
    {
        services.AddSingleton<RedisRuntime>();
        services.AddSingleton<IReadCache>(sp => sp.GetRequiredService<RedisRuntime>());
        return services;
    }
}
