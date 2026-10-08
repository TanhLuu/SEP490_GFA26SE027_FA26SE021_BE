using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Meetings;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class MeetingTests
{
    [Fact]
    public async Task Meeting_FullLifecycle_CreateAcceptRescheduleComplete()
    {
        var clock = new Clock(); await using var f = Factory(clock); await f.InitializeAsync(); var p = await Connected(f);
        using var a = Client(f, p.A, p.Creator); using var b = Client(f, p.B, p.Other);
        var meeting = await Create(a, p);
        var detail = await Detail(a, p.A, meeting.MeetingId);
        Assert.Equal("PROPOSED", meeting.Status); Assert.Equal(0, meeting.Version);
        Assert.Equal("ACCEPTED", Assert.Single(detail.Participants, x => x.AccountId == p.Creator).ResponseStatus);
        Assert.Equal("PENDING", Assert.Single(detail.Participants, x => x.AccountId == p.Other).ResponseStatus);
        var third = Guid.NewGuid(); using var stranger = Client(f, third, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{Root(third)}/meetings/{meeting.MeetingId}")).StatusCode);
        foreach (var role in new[] { "ASSOCIATION_ADMIN", "SUPER_ADMIN" })
        {
            using var admin = Client(f, p.A, p.Creator, role);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync($"{Root(p.A)}/meetings/{meeting.MeetingId}")).StatusCode);
        }
        await Status(a, $"{Root(p.A)}/meetings/{meeting.MeetingId}/complete", new { expectedVersion = 0 }, HttpStatusCode.Conflict);
        meeting = await Post(b, $"{Root(p.B)}/meetings/{meeting.MeetingId}/accept");
        Assert.Equal("CONFIRMED", meeting.Status); Assert.Equal(1, meeting.Version);
        Assert.Single((await History(a, p.A, meeting.MeetingId)).Items, x => x.EventType == "CONFIRMED");
        await Status(b, $"{Root(p.B)}/meetings/{meeting.MeetingId}/accept", new { }, HttpStatusCode.Conflict);
        meeting = await Post(a, $"{Root(p.A)}/meetings/{meeting.MeetingId}/reschedule", new
        {
            expectedVersion = 1,
            startsAt = meeting.StartsAt.AddHours(1),
            endsAt = meeting.EndsAt.AddHours(1)
        });
        Assert.Equal("PROPOSED", meeting.Status); Assert.Equal(2, meeting.Version);
        Assert.Equal("PENDING", Assert.Single((await Detail(a, p.A, meeting.MeetingId)).Participants, x => x.AccountId == p.Other).ResponseStatus);
        await Status(a, $"{Root(p.A)}/meetings/{meeting.MeetingId}/cancel", new { expectedVersion = 1 }, HttpStatusCode.Conflict);
        meeting = await Post(b, $"{Root(p.B)}/meetings/{meeting.MeetingId}/accept");
        Assert.Equal(3, meeting.Version);
        clock.UtcNow = meeting.StartsAt;
        meeting = await Post(b, $"{Root(p.B)}/meetings/{meeting.MeetingId}/complete", new { expectedVersion = 3 });
        Assert.Equal("COMPLETED", meeting.Status); Assert.Equal(4, meeting.Version);
        await Status(b, $"{Root(p.B)}/meetings/{meeting.MeetingId}/accept", new { }, HttpStatusCode.Conflict);
        var history = (await History(a, p.A, meeting.MeetingId)).Items;
        Assert.Equal(5, history.Count); Assert.Equal(2, history.Count(x => x.EventType == "CONFIRMED"));
        Assert.Single(history, x => x.EventType == "RESCHEDULED"); Assert.Single(history, x => x.EventType == "COMPLETED");
        Assert.All(history, x => Assert.DoesNotContain("private-description-marker", x.Details!));
        await f.InspectAsync(async db =>
        {
            Assert.Equal("CONNECTED", (await db.Connections.SingleAsync()).Status); Assert.Empty(await db.ConnectionOutcomes.ToListAsync());
            Assert.Equal(5, await db.Outbox.CountAsync());
        });
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);
    }
    private sealed record Pair(Guid A, Guid B, Guid Creator, Guid Other, Guid Connection);
    private static FoundationFactory Factory(Clock? clock = null) => new(clock ?? new Clock(), verifiedMeetingAccounts: true);
    private static async Task<Pair> Connected(FoundationFactory f)
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var creator = Guid.NewGuid(); var other = Guid.NewGuid();
        f.Meetings.Accounts[creator] = a; f.Meetings.Accounts[other] = b;
        var c = Connection.Request(a, b, DateTimeOffset.UtcNow); c.Transition(b, "CONNECTED", 0, DateTimeOffset.UtcNow);
        await f.InspectAsync(async db => { db.Connections.Add(c); await db.SaveChangesAsync(); });
        return new(a, b, creator, other, c.ConnectionId);
    }
    private static HttpClient Client(FoundationFactory f, Guid company, Guid account, string role = "BUSINESS_OWNER")
    {
        var c = f.CreateClient(); c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            FoundationFactory.Token(company, accountId: account, role: role, tenantId: role == "BUSINESS_OWNER" ? null : Guid.NewGuid(), staffPermission: true));
        return c;
    }
    private static string Root(Guid company) => $"/api/companies/{company}/b2b";
    private static object Input(Pair p, params ParticipantIdentity[] extras) => new
    {
        title = "Private coordination",
        description = "private-description-marker",
        meetingType = "ONLINE",
        meetingUrl = "https://meeting.test/?token=private-url-marker",
        startsAt = new DateTimeOffset(2026, 10, 7, 13, 0, 0, TimeSpan.Zero),
        endsAt = new DateTimeOffset(2026, 10, 7, 14, 0, 0, TimeSpan.Zero),
        invitedParticipants = new[] { new ParticipantIdentity(p.B, p.Other) }.Concat(extras).ToArray()
    };
    private static async Task<MeetingView> Create(HttpClient client, Pair p, params ParticipantIdentity[] extras) =>
        await Post(client, $"{Root(p.A)}/connections/{p.Connection}/meetings", Input(p, extras), HttpStatusCode.Created);
    private static async Task<MeetingView> Post(HttpClient client, string path, object? body = null, HttpStatusCode status = HttpStatusCode.OK)
    {
        using var response = await client.PostAsJsonAsync(path, body ?? new { });
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MeetingView>())!;
    }
    private static async Task Status(HttpClient client, string path, object body, HttpStatusCode status)
    {
        using var response = await client.PostAsJsonAsync(path, body); Assert.Equal(status, response.StatusCode);
    }
    private static async Task<MeetingDetailView> Detail(HttpClient client, Guid company, Guid meeting) =>
        (await client.GetFromJsonAsync<MeetingDetailView>($"{Root(company)}/meetings/{meeting}"))!;
    private static async Task<PagedResult<MeetingHistoryView>> History(HttpClient client, Guid company, Guid meeting) =>
        (await client.GetFromJsonAsync<PagedResult<MeetingHistoryView>>($"{Root(company)}/meetings/{meeting}/history?pageSize=100"))!;

}
