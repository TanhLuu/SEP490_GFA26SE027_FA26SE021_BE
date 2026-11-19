using BizConnect.InsightsAudit.Infrastructure.External;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests;

public sealed class AuditRefreshTests
{
    [Fact]
    public async Task RefreshCoalescesForSixtySecondsAndKeepsScopeCachesSeparate()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var clock = new Clock();
        using var refresh = new AuditRefresh(services.GetRequiredService<IServiceScopeFactory>(),
            new ConfigurationBuilder().Build(), clock, NullLogger<AuditRefresh>.Instance);
        var tenant = Guid.NewGuid();
        var first = await refresh.RefreshAsync(tenant, default);
        clock.Now = clock.Now.AddSeconds(59);
        Assert.Same(first, await refresh.RefreshAsync(tenant, default));
        Assert.NotSame(first, await refresh.RefreshAsync(Guid.NewGuid(), default));
        Assert.NotSame(first, await refresh.RefreshAsync(null, default));
        clock.Now = clock.Now.AddSeconds(2);
        Assert.NotSame(first, await refresh.RefreshAsync(tenant, default));
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
