using BizConnect.CommunityEvent.Domain;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Events;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class EventFlowTests
{
    private static string Route(ContentTestHost h) => $"/api/tenants/{h.Tenant}/events";
    private static EventConfiguration Config(bool paid = false, int? capacity = null, string visibility = "PUBLIC") =>
        new("Conference", DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(1).AddHours(2), EnumText.Parse<ContentVisibility>(visibility), paid, capacity, VenueName: "Test venue");
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    private static async Task<EventDto> Create(ContentTestHost h, HttpClient admin, EventConfiguration? config = null) =>
        await Read<EventDto>(await admin.PostAsJsonAsync(Route(h), config ?? Config()));
    private static async Task<EventDto> Transition(ContentTestHost h, HttpClient admin, EventDto e, string op) =>
        await Read<EventDto>(await admin.PostAsJsonAsync($"{Route(h)}/{e.EventId}/{op}", new EventVersionRequest(e.Version)));
    private static async Task<EventDto> Open(ContentTestHost h, HttpClient admin, EventConfiguration? config = null)
    {
        var e = await Create(h, admin, config); e = await Transition(h, admin, e, "publish"); return await Transition(h, admin, e, "open");
    }
    private static Task<HttpResponseMessage> Register(ContentTestHost h, HttpClient client, EventDto e) => client.PostAsync($"{Route(h)}/{e.EventId}/registrations", null);

    [Fact]
    public async Task MembersOnlyRequiresAuthoritativeMembershipAndUnsupportedVisibilityIsRejected()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var e = await Open(h, admin, Config(visibility: "MEMBERS_ONLY"));
        Assert.Equal(HttpStatusCode.Forbidden, (await Register(h, owner, e)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync($"{Route(h)}/{e.EventId}")).StatusCode);
        Assert.Empty((await Read<PageResult<EventSummary>>(await owner.GetAsync(Route(h) + "/available"))).Items);
        h.EventBoundary.MemberActive = true;
        var r = await Read<EventRegistrationDto>(await Register(h, owner, e)); Assert.Equal(h.EventBoundary.Membership, r.MembershipId);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Route(h), new {title="Conference",startsAt=DateTimeOffset.UtcNow.AddDays(1),endsAt=DateTimeOffset.UtcNow.AddDays(2),visibility="TARGETED"})).StatusCode);
        await using var production = new ContentTestHost();
        production.IntegrationConfigure = builder => builder.ConfigureServices(services =>
            services.AddHttpClient<BizConnect.CommunityEvent.API.Integration.CompanyMembershipClient>()
                .ConfigurePrimaryHttpMessageHandler(() => new UnavailableCompany()));
        using var prodAdmin = await production.InitializeAsync(); using var prodOwner = production.Client("BUSINESS_OWNER");
        var free = await Open(production, prodAdmin);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Register(production, prodOwner, free)).StatusCode);
    }

    // A deterministic upstream outage, independent of whether Company happens to be running locally.
    private sealed class UnavailableCompany : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    }

}
