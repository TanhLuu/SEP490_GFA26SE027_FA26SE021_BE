using System.Diagnostics;
using BizConnect.Caching;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

/// <summary>Shared Redis building block with both instances unreachable (closed loopback port): every path must fall
/// back to the authoritative source or a local limit instead of failing or waiting on each request.</summary>
public class RedisResilienceTests
{
    private sealed record Plan(string Code, int Price);

    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "redis-tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static RedisRuntime Unreachable(bool rateLimits = false) => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Redis:Cache:Enabled"] = "true",
        ["Redis:Control:Enabled"] = "true",
        ["Redis:Cache:Connection"] = "127.0.0.1:1",
        ["Redis:Control:Connection"] = "127.0.0.1:1",
        ["Redis:TimeoutMilliseconds"] = "200",
        ["Redis:RateLimits:Enabled"] = rateLimits ? "true" : "false",
    }).Build(), new Environment(), NullLogger<RedisRuntime>.Instance);

    [Fact(DisplayName = "REDIS-TC01: Redis không kết nối được thì đọc từ nguồn và các lần sau không chờ Redis")]
    public async Task Read_falls_back_to_source_then_skips_redis_during_cooldown()
    {
        await using var redis = Unreachable();
        var loads = 0;
        Task<Plan> Source(CancellationToken _) { loads++; return Task.FromResult(new Plan("BASIC", 100)); }

        Assert.Equal(new Plan("BASIC", 100), await redis.ReadAsync("platform", "plans", new { page = 1 }, 30, Source, default));
        var clock = Stopwatch.StartNew();
        Assert.Equal(new Plan("BASIC", 100), await redis.ReadAsync("platform", "plans", new { page = 1 }, 30, Source, default));
        Assert.True(clock.ElapsedMilliseconds < 100, $"second read waited {clock.ElapsedMilliseconds} ms");
        Assert.Equal(2, loads);
    }

    [Fact(DisplayName = "REDIS-TC02: Nhiều request cùng trượt cache chỉ đọc nguồn một lần")]
    public async Task Concurrent_misses_share_one_source_load()
    {
        await using var redis = Unreachable();
        await redis.ReadAsync("platform", "warm-up", 0, 30, _ => Task.FromResult(0), default); // enter cooldown
        var loads = 0;
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<Plan> Source(CancellationToken _) { Interlocked.Increment(ref loads); await gate.Task; return new Plan("PRO", 250); }

        var reads = Enumerable.Range(0, 8).Select(_ => redis.ReadAsync("platform", "plans", new { page = 1 }, 30, Source, default)).ToArray();
        await Task.Delay(50);
        gate.SetResult();
        var results = await Task.WhenAll(reads);

        Assert.Equal(1, loads);
        Assert.All(results, r => Assert.Equal(new Plan("PRO", 250), r));
        Assert.Equal(8, results.Distinct(ReferenceEqualityComparer.Instance).Count()); // each caller owns its copy
    }

    [Fact(DisplayName = "REDIS-TC03: Lỗi nguồn dữ liệu không bị nuốt thành lỗi cache")]
    public async Task Source_errors_propagate()
    {
        await using var redis = Unreachable();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            redis.ReadAsync<Plan>("platform", "plans", new { page = 2 }, 30, _ => throw new InvalidOperationException("source"), default));
    }

    [Fact(DisplayName = "REDIS-TC04: Ghi dữ liệu khi Redis sập không phải chờ Redis")]
    public async Task Invalidation_during_outage_does_not_wait()
    {
        await using var redis = Unreachable();
        await redis.InvalidateAsync(); // first attempt fails and starts the cooldown
        var clock = Stopwatch.StartNew();
        await redis.InvalidateAsync();
        redis.MarkWritten();
        Assert.True(clock.ElapsedMilliseconds < 100, $"invalidation waited {clock.ElapsedMilliseconds} ms");
    }

    [Fact(DisplayName = "REDIS-TC05: Redis control sập thì vẫn giới hạn tần suất cục bộ, không trả 503")]
    public async Task Rate_limit_falls_back_to_local_window()
    {
        await using var redis = Unreachable(rateLimits: true);
        var passed = 0;
        var middleware = new RedisHttpMiddleware(_ => { passed++; return Task.CompletedTask; });
        RedisRateSelector rule = _ => new RedisRateRule("login", "203.0.113.7", 2, 60);
        var statuses = new List<int>();
        for (var i = 0; i < 3; i++)
        {
            var context = new DefaultHttpContext();
            context.Request.Method = HttpMethods.Get;
            context.Response.Body = new MemoryStream();
            await middleware.InvokeAsync(context, redis, [rule]);
            statuses.Add(context.Response.StatusCode);
        }

        Assert.Equal(2, passed);
        Assert.Equal([200, 200, 429], statuses);
    }

    [Fact(DisplayName = "REDIS-TC06: Bộ đếm cục bộ mở cửa sổ mới khi hết thời gian")]
    public void Local_counter_resets_after_window()
    {
        var counter = new LocalRateCounter();
        Assert.Equal(1, counter.Increment("p", "a", 1).Count);
        Assert.Equal(2, counter.Increment("p", "a", 1).Count);
        Assert.Equal(1, counter.Increment("p", "b", 1).Count); // callers are counted separately
        Thread.Sleep(1100);
        Assert.Equal(1, counter.Increment("p", "a", 1).Count);
    }
}
