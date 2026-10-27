using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Meetings;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class MeetingTests
{
    [Fact]
    public async Task Either_side_reschedules_and_the_opposite_side_must_confirm_each_new_time()
    {
        var clock = new Clock(new(2040, 1, 15, 12, 0, 0, TimeSpan.Zero));
        await using var f = new FoundationFactory(clock, verifiedMeetingAccounts:true, memberBenefits:new MeetingBenefits());
        await f.InitializeAsync(); var p=await Connected(f,clock.UtcNow);
        using var a=Client(f,p.A,p.Creator); using var b=Client(f,p.B,p.Other);
        var meeting=await Create(a,p,clock.UtcNow);
        meeting=await Post(b,$"{Root(p.B)}/meetings/{meeting.MeetingId}/accept");
        foreach(var proposerIsB in new[]{true,false,true}) {
            var proposer=proposerIsB ? b : a; var recipient=proposerIsB ? a : b;
            var proposerCompany=proposerIsB ? p.B : p.A; var recipientCompany=proposerIsB ? p.A : p.B;
            var proposerAccount=proposerIsB ? p.Other : p.Creator; var recipientAccount=proposerIsB ? p.Creator : p.Other;
            var previousVersion=meeting.Version;
            var start=meeting.StartsAt.AddHours(1); var end=meeting.EndsAt.AddHours(1);
            meeting=await Post(proposer,$"{Root(proposerCompany)}/meetings/{meeting.MeetingId}/reschedule",
                new {expectedVersion=previousVersion,startsAt=start,endsAt=end});
            Assert.Equal("PROPOSED",meeting.Status); Assert.Equal(p.Creator,meeting.CreatedByAccountId);
            var detail=await Detail(a,p.A,meeting.MeetingId);
            Assert.Equal("ACCEPTED",detail.Participants.Single(x=>x.AccountId==proposerAccount).ResponseStatus);
            Assert.Equal("PENDING",detail.Participants.Single(x=>x.AccountId==recipientAccount).ResponseStatus);
            Assert.Null(detail.Participants.Single(x=>x.AccountId==recipientAccount).RespondedAt);
            await Status(proposer,$"{Root(proposerCompany)}/meetings/{meeting.MeetingId}/accept",new {},HttpStatusCode.Conflict);
            await Status(recipient,$"{Root(recipientCompany)}/meetings/{meeting.MeetingId}/reschedule",
                new {expectedVersion=previousVersion,startsAt=start.AddHours(1),endsAt=end.AddHours(1)},HttpStatusCode.Conflict);
            meeting=await Post(recipient,$"{Root(recipientCompany)}/meetings/{meeting.MeetingId}/accept");
            Assert.Equal("CONFIRMED",meeting.Status);
        }
        using var uninvited=Client(f,p.A,Guid.NewGuid());
        await Status(uninvited,$"{Root(p.A)}/meetings/{meeting.MeetingId}/reschedule",
            new {expectedVersion=meeting.Version,startsAt=meeting.StartsAt.AddHours(1),endsAt=meeting.EndsAt.AddHours(1)},HttpStatusCode.Forbidden);
        Assert.Equal(3,(await History(a,p.A,meeting.MeetingId)).Items.Count(x=>x.EventType=="RESCHEDULED"));
    }

    [Theory]
    [InlineData(2020)]
    [InlineData(2040)]
    public async Task Meeting_FullLifecycle_CreateAcceptRescheduleComplete(int year)
    {
        var clock = new Clock(new(year, 1, 15, 12, 0, 0, TimeSpan.Zero));
        var benefits = new MeetingBenefits();
        await using var f = new FoundationFactory(clock, verifiedMeetingAccounts: true, memberBenefits: benefits);
        await f.InitializeAsync(); var p = await Connected(f, clock.GetUtcNow());
        using var a = Client(f, p.A, p.Creator); using var b = Client(f, p.B, p.Other);
        var meeting = await Create(a, p, clock.GetUtcNow());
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
        var consumed = Assert.Single(benefits.Consumed);
        Assert.Equal(p.Tenant, consumed.TenantId); Assert.Equal(p.A, consumed.CompanyId);
        Assert.Equal("B2B_MEETING_REQUEST", consumed.BenefitCode); Assert.Equal(1, consumed.Quantity);
        Assert.Empty(benefits.Released);
        await f.InspectAsync(async db =>
        {
            Assert.Equal(ConnectionStatus.CONNECTED, (await db.Connections.SingleAsync()).Status);
            Assert.Equal(5, await db.Outbox.CountAsync());
        });
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider, IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
    private sealed class MeetingBenefits : Application.MembershipBenefits.IMemberBenefitBoundary
    {
        public List<Application.MembershipBenefits.MemberBenefitRequest> Consumed { get; } = [];
        public List<Application.MembershipBenefits.MemberBenefitRequest> Released { get; } = [];
        public Task<Application.MembershipBenefits.MemberBenefitResult> ConsumeAsync(Application.MembershipBenefits.MemberBenefitRequest request, CancellationToken ct)
        {
            Consumed.Add(request);
            return Task.FromResult(new Application.MembershipBenefits.MemberBenefitResult(true, null, 0, null, null));
        }
        public Task ReleaseAsync(Application.MembershipBenefits.MemberBenefitRequest request, CancellationToken ct)
        { Released.Add(request); return Task.CompletedTask; }
        public Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct) =>
            throw new InvalidOperationException("Meeting creation must consume its own reservation.");
    }
    private sealed record Pair(Guid A, Guid B, Guid Creator, Guid Other, Guid Connection, Guid Tenant);
    private static async Task<Pair> Connected(FoundationFactory f, DateTimeOffset now)
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var creator = Guid.NewGuid(); var other = Guid.NewGuid();
        f.Meetings.Accounts[creator] = a; f.Meetings.Accounts[other] = b;
        var tenant = Guid.NewGuid();
        var c = Connection.Request(a, b, now); c.Transition(b, "CONNECTED", 0, now);
        await f.InspectAsync(async db => {
            db.Connections.Add(c);
            db.ConnectionContexts.Add(ConnectionContext.Create(c.ConnectionId, tenant, "DIRECT", null, now));
            await db.SaveChangesAsync();
        });
        return new(a, b, creator, other, c.ConnectionId, tenant);
    }
    private static HttpClient Client(FoundationFactory f, Guid company, Guid account, string role = "BUSINESS_OWNER")
    {
        var c = f.CreateClient(); c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            FoundationFactory.Token(company, accountId: account, role: role, tenantId: role == "BUSINESS_OWNER" ? null : Guid.NewGuid(), staffPermission: true));
        return c;
    }
    private static string Root(Guid company) => $"/api/companies/{company}/b2b";
    private static object Input(Pair p, DateTimeOffset now, params ParticipantIdentity[] extras) => new
    {
        title = "Private coordination",
        description = "private-description-marker",
        meetingType = "ONLINE",
        meetingUrl = "https://meeting.test/?token=private-url-marker",
        startsAt = now.AddHours(1),
        endsAt = now.AddHours(2),
        invitedParticipants = new[] { new ParticipantIdentity(p.B, p.Other) }.Concat(extras).ToArray()
    };
    private static async Task<MeetingView> Create(HttpClient client, Pair p, DateTimeOffset now, params ParticipantIdentity[] extras) =>
        await Post(client, $"{Root(p.A)}/connections/{p.Connection}/meetings", Input(p, now, extras), HttpStatusCode.Created);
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
