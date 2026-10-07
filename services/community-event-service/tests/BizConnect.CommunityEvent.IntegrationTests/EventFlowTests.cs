using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MediatR;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceCreated;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceRejected;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentFailed;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class EventFlowTests
{
    private static string Route(ContentTestHost h) => $"/api/tenants/{h.Tenant}/events";
    private static EventConfiguration Config(bool paid = false, int? capacity = null, string visibility = "PUBLIC") =>
        new("Conference", DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(1).AddHours(2), visibility, paid, capacity);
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
    private static Func<Task> Rendezvous()
    {
        var count = 0; var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return async () => { if (Interlocked.Increment(ref count) == 2) ready.TrySetResult(); await ready.Task.WaitAsync(TimeSpan.FromSeconds(20)); };
    }
    private static EventFeeNotice Notice(ContentTestHost h, EventRegistrationDto r, Guid? invoice, string kind = "EventFeeInvoiceCreated") =>
        new(Guid.NewGuid(), kind, 1, h.Tenant, r.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, DateTimeOffset.UtcNow);
    private static async Task Handle(ContentTestHost h, EventFeeNotice notice)
    {
        await using var scope = h.Services.CreateAsyncScope();
        IRequest command = notice.Kind switch
        {
            "EventFeeInvoiceCreated" => new HandleEventFeeInvoiceCreatedCommand(notice),
            "EventFeePaymentVerified" => new HandleEventFeePaymentVerifiedCommand(notice),
            "EventFeeInvoiceRejected" => new HandleEventFeeInvoiceRejectedCommand(notice),
            "EventFeePaymentFailed" => new HandleEventFeePaymentFailedCommand(notice),
            _ => throw new ArgumentException("Unsupported Billing notice.")
        };
        await scope.ServiceProvider.GetRequiredService<ISender>().Send(command);
    }
    private static async Task<EventRegistrationDto> Mine(ContentTestHost h, HttpClient client, EventDto e) =>
        await Read<EventRegistrationDto>(await client.GetAsync($"{Route(h)}/{e.EventId}/registrations/me"));

    [Fact]
    public async Task MembersOnlyRequiresAuthoritativeMembershipAndTargetedCannotPublish()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var e = await Open(h, admin, Config(visibility: "MEMBERS_ONLY"));
        Assert.Equal(HttpStatusCode.Forbidden, (await Register(h, owner, e)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync($"{Route(h)}/{e.EventId}")).StatusCode);
        Assert.Empty((await Read<PageResult<EventSummary>>(await owner.GetAsync(Route(h) + "/available"))).Items);
        h.EventBoundary.MemberActive = true;
        var r = await Read<EventRegistrationDto>(await Register(h, owner, e)); Assert.Equal(h.EventBoundary.Membership, r.MembershipId);
        var targeted = await Create(h, admin, Config(visibility: "TARGETED"));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"{Route(h)}/{targeted.EventId}/publish", new EventVersionRequest(targeted.Version))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Register(h, owner, targeted)).StatusCode);
        await using var production = new ContentTestHost(); using var prodAdmin = await production.InitializeAsync(); using var prodOwner = production.Client("BUSINESS_OWNER");
        var free = await Open(production, prodAdmin);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Register(production, prodOwner, free)).StatusCode);
    }

}
