using BizConnect.CommunityEvent.Domain;
using System.Net;
using System.Net.Http.Json;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class EventQuotaTests
{
    private sealed class Clock : TimeProvider { public DateTimeOffset Now = new(2026, 10, 10, 8, 0, 0, TimeSpan.Zero); public override DateTimeOffset GetUtcNow() => Now; }
    [Fact]
    public async Task DraftAndCancelledEventsConsumeMonthlyQuota_IsolatedByTenant_AndNextMonthResets()
    {
        var clock = new Clock(); var policy = new ControlledEventQuota { Limit = 1 };
        await using var host = new ContentTestHost(useEventFake: true, clock: clock);
        host.IntegrationConfigure = builder => builder.ConfigureServices(services => { services.RemoveAll<IEventQuotaPolicy>(); services.AddSingleton<IEventQuotaPolicy>(policy); });
        using var initialized = await host.InitializeAsync();
        Assert.Same(policy, host.Services.GetRequiredService<IEventQuotaPolicy>());
        using var admin = host.Client(eventPermissions: true);
        var path = $"/api/tenants/{host.Tenant}/events";
        var config = new EventConfiguration("Quota", clock.Now.AddDays(2), clock.Now.AddDays(2).AddHours(1), ContentVisibility.PUBLIC);
        using var first = await admin.PostAsJsonAsync(path, config);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var e = (await first.Content.ReadFromJsonAsync<EventDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"{path}/{e.EventId}/cancel", new EventVersionRequest(e.Version))).StatusCode);
        var denied = await admin.PostAsJsonAsync(path, config);
        Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        Assert.Contains("EVENT_QUOTA_EXCEEDED", await denied.Content.ReadAsStringAsync());
        var usage = await admin.GetFromJsonAsync<EventQuotaUsage>(path + "/quota-usage");
        Assert.Equal(1, usage!.UsageValue); Assert.Equal(1, usage.LimitValue);
        using var other = host.Client(tenant: Guid.NewGuid(), eventPermissions: true);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(path + "/quota-usage")).StatusCode);
        policy.Limit = 0;
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(path, config)).StatusCode);
        clock.Now = clock.Now.AddMonths(1); policy.Limit = 1;
        var next = config with { StartsAt = clock.Now.AddDays(1), EndsAt = clock.Now.AddDays(1).AddHours(1) };
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(path, next)).StatusCode);
        Assert.Equal(1, (await admin.GetFromJsonAsync<EventQuotaUsage>(path + "/quota-usage"))!.UsageValue);
    }
}
