using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Application.AiAdministration;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.PlatformTenant.IntegrationTests;

internal sealed class TestLiveUsage : ITenantLiveUsageReader
{
    private static readonly Dictionary<Guid, long> Active = new();
    internal static void ForTenant(PlatformTenantWebApplicationFactory factory, Guid tenant, long active)
    {
        // The factory registers this read-only owner fixture before constructing its container.
        Active[tenant] = active;
    }
    public Task<TenantLiveUsage> ReadAsync(Guid tenant, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        return Task.FromResult(new TenantLiveUsage(tenant, Active.GetValueOrDefault(tenant), 0, 0, now.AddDays(-1), now.AddDays(1), now));
    }
    public Task<AiTenantUsage> AnalysesAsync(Guid tenant, CancellationToken ct) =>
        Task.FromResult(new AiTenantUsage(tenant, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1), 0, 100, 100, 0, 0));
}
