using BizConnect.Caching;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.Gateway.Tests;

public sealed class RedisFactAttribute : FactAttribute
{
    public RedisFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BIZCONNECT_REDIS_TEST_ENV") is null)
            Skip = "Requires isolated Redis test credentials.";
    }
}

public sealed class RedisInfrastructureTests
{
    private sealed class EnvironmentInfo : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Test";
        public string ApplicationName { get; set; } = "RedisTests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static IConfiguration Configuration(bool live, string prefix)
    {
        var values = new Dictionary<string, string?> { ["Redis:KeyPrefix"] = prefix,
            ["Redis:Cache:Enabled"] = live.ToString(), ["Redis:Control:Enabled"] = live.ToString(),
            ["Redis:RateLimits:Enabled"] = live.ToString() };
        if (live)
        {
            var secrets = File.ReadAllLines(Environment.GetEnvironmentVariable("BIZCONNECT_REDIS_TEST_ENV")!)
                .Where(x => x.Contains('=')).Select(x => x.Split('=', 2)).ToDictionary(x => x[0], x => x[1]);
            var cachePort = int.Parse(secrets["REDIS_CACHE_PORT"], System.Globalization.CultureInfo.InvariantCulture);
            var controlPort = int.Parse(secrets["REDIS_CONTROL_PORT"], System.Globalization.CultureInfo.InvariantCulture);
            Assert.InRange(cachePort, 1024, 65535); Assert.InRange(controlPort, 1024, 65535);
            values["Redis:Cache:Connection"] = $"127.0.0.1:{cachePort},password=" + secrets["REDIS_CACHE_PASSWORD"];
            values["Redis:Control:Connection"] = $"127.0.0.1:{controlPort},password=" + secrets["REDIS_CONTROL_PASSWORD"];
        }
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Fact]
    public async Task Disabled_cache_uses_source_and_does_not_swallow_source_errors()
    {
        await using var cache = new RedisRuntime(Configuration(false, "test-disabled"), new EnvironmentInfo(), NullLogger<RedisRuntime>.Instance);
        var calls = 0;
        Task<string> Source(CancellationToken ct) { calls++; return Task.FromResult("source"); }
        Assert.Equal("source", await cache.ReadAsync("a", "read", "key", 60, Source, default));
        Assert.Equal(1, calls);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cache.ReadAsync<string>("a", "read", "key", 60,
            _ => throw new InvalidOperationException("Source failure"), default));
    }

    [RedisFact]
    public async Task Shared_cache_separates_scopes_and_late_writer_cannot_repopulate_reset()
    {
        var config = Configuration(true, "redis-test-" + Guid.NewGuid().ToString("N"));
        await using var one = new RedisRuntime(config, new EnvironmentInfo(), NullLogger<RedisRuntime>.Instance);
        await using var two = new RedisRuntime(config, new EnvironmentInfo(), NullLogger<RedisRuntime>.Instance);
        var calls = 0;
        Task<string> Source(CancellationToken ct) => Task.FromResult("value-" + Interlocked.Increment(ref calls));
        Assert.Equal("value-1", await one.ReadAsync("a", "read", "key", 2, Source, default));
        Assert.Equal("value-1", await two.ReadAsync("a", "read", "key", 2, Source, default));
        Assert.Equal("value-2", await two.ReadAsync("b", "read", "key", 2, Source, default));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = one.ReadAsync("a", "read", "late", 2, async _ => { started.SetResult(); await release.Task; return "old"; }, default);
        await started.Task;
        await two.InvalidateAsync();
        release.SetResult();
        Assert.Equal("old", await pending);
        Assert.Equal("value-3", await two.ReadAsync("a", "read", "late", 2, Source, default));
        await Task.Delay(2100);
        Assert.Equal("value-4", await one.ReadAsync("a", "read", "late", 2, Source, default));
    }

    [Fact]
    public async Task Dependency_outage_uses_source_but_security_counter_fails_closed()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Redis:Cache:Enabled"] = "true", ["Redis:Control:Enabled"] = "true",
            ["Redis:RateLimits:Enabled"] = "true", ["Redis:TimeoutMilliseconds"] = "50",
            ["Redis:Cache:Connection"] = "127.0.0.1:1", ["Redis:Control:Connection"] = "127.0.0.1:1" }).Build();
        await using var runtime = new RedisRuntime(configuration, new EnvironmentInfo(), NullLogger<RedisRuntime>.Instance);
        Assert.Equal("source", await runtime.ReadAsync("a", "read", "key", 60, _ => Task.FromResult("source"), default));
        var context = new DefaultHttpContext(); context.Response.Body = new MemoryStream();
        var invoked = false;
        var middleware = new RedisHttpMiddleware(_ => { invoked = true; return Task.CompletedTask; });
        await middleware.InvokeAsync(context, runtime, [_ => new RedisRateRule("login", "caller", 10, 60)]);
        Assert.False(invoked); Assert.Equal(503, context.Response.StatusCode);
        Assert.Equal("1", context.Response.Headers.RetryAfter.ToString());
    }

    [RedisFact]
    public async Task Distributed_rate_counter_is_atomic_and_middleware_returns_retry_after()
    {
        var config = Configuration(true, "redis-rate-" + Guid.NewGuid().ToString("N"));
        await using var one = new RedisRuntime(config, new EnvironmentInfo(), NullLogger<RedisRuntime>.Instance);
        await using var two = new RedisRuntime(config, new EnvironmentInfo(), NullLogger<RedisRuntime>.Instance);
        var counters = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => (i % 2 == 0 ? one : two).IncrementAsync("login", "caller", 10, default)));
        Assert.All(counters, x => Assert.True(x.Available));
        Assert.Equal(Enumerable.Range(1, 12).Select(x => (long)x), counters.Select(x => x.Count).Order());
        var context = new DefaultHttpContext(); context.Response.Body = new MemoryStream();
        var called = false;
        var middleware = new RedisHttpMiddleware(_ => { called = true; return Task.CompletedTask; });
        await middleware.InvokeAsync(context, one, [_ => new RedisRateRule("login", "caller", 12, 10)]);
        Assert.False(called); Assert.Equal(429, context.Response.StatusCode);
        Assert.True(int.Parse(context.Response.Headers.RetryAfter!) > 0);
    }
}
