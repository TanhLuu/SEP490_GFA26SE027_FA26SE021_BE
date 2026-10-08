using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessCards;
using BizConnect.B2BNetworking.Application.Outcomes;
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

public sealed class OutcomeCardTests
{
    [Fact]
    public async Task Outcome_Confirmation_AndInteractionHistory_FullFlow()
    {
        await using var f = Factory(); await f.InitializeAsync(); var p = await Setup(f);
        using var a = Client(f, p.A, p.OwnerA); using var b = Client(f, p.B, p.OwnerB);
        var third = Guid.NewGuid(); using var stranger = Client(f, third, Guid.NewGuid());
        foreach (var state in new[] { "CONFIRMED", "ACKNOWLEDGED", "DISPUTED" })
        {
            var outcome = await Report(a, p);
            var route = $"{Root(p.B)}/outcomes/{outcome.ConnectionOutcomeId}/responses";
            await Status(stranger, $"{Root(third)}/outcomes/{outcome.ConnectionOutcomeId}/responses", new { status = state }, HttpStatusCode.NotFound);
            using var admin = Client(f, p.A, p.OwnerA, "ASSOCIATION_ADMIN");
            using var hidden = await admin.GetAsync($"{Root(p.A)}/outcomes/{outcome.ConnectionOutcomeId}"); Assert.Equal(HttpStatusCode.Forbidden, hidden.StatusCode);
            if (state == "DISPUTED") await Status(b, route, new { status = state, comment = " " }, HttpStatusCode.BadRequest);
            f.Sql.FailOutboxWrites = true;
            await Status(b, route, new { status = state, comment = "private-comment-marker" }, HttpStatusCode.InternalServerError);
            f.Sql.FailOutboxWrites = false;
            var response = await Post<OutcomeConfirmationView>(b, route, new { status = state, comment = "private-comment-marker", companyId = p.A });
            Assert.Equal(p.B, response.CompanyId);
            await Status(b, route, new { status = "CONFIRMED" }, HttpStatusCode.Conflict);
            var detail = (await a.GetFromJsonAsync<OutcomeView>($"{Root(p.A)}/outcomes/{outcome.ConnectionOutcomeId}"))!;
            Assert.Equal(state == "CONFIRMED", detail.IsBilaterallyConfirmed); Assert.Equal(state, detail.CounterpartyConfirmationStatus);
            Assert.Equal("FOLLOW_UP", detail.OutcomeType); Assert.Equal("private-summary-marker", detail.Summary);
            await Post<OutcomeConfirmationView>(a, $"{Root(p.A)}/outcomes/{outcome.ConnectionOutcomeId}/responses", new { status = "CONFIRMED" });
        }
        await f.InspectAsync(async db =>
        {
            Assert.Equal(6, await db.OutcomeConfirmations.CountAsync()); Assert.Equal("CONNECTED", (await db.Connections.SingleAsync()).Status);
            Assert.All(await db.Outbox.ToListAsync(), x => { Assert.DoesNotContain("private-comment-marker", x.Payload); Assert.DoesNotContain("private-summary-marker", x.Payload); });
        });
        await f.InspectAsync(async db =>
        {
            var now = new Clock().UtcNow; var meeting = Meeting.Create(p.Connection!.Value, p.OwnerA, "Meeting", "private-meeting-marker", "OFFLINE", "Office", null, now.AddHours(1), now.AddHours(2), now);
            db.Meetings.Add(meeting); db.MeetingHistories.Add(MeetingHistory.Record(meeting.MeetingId, "CREATED", "Meeting created", p.OwnerA, now));
            db.BusinessIntroductions.Add(BusinessIntroduction.Send("BUSINESS", p.A, p.A, p.B, null, null, "private-introduction-marker", now));
            var conversation = Conversation.Open(await db.Connections.SingleAsync(), p.A, now); db.Conversations.Add(conversation);
            db.Messages.Add(Message.Send(conversation.ConversationId, p.OwnerA, p.A, "TEXT", "private-chat-marker", null, 0, 10000, now));
            await db.SaveChangesAsync();
        });
        var before = await Counts(f);
        using var interactions = await a.GetAsync($"{Root(p.A)}/interactions?pageSize=100"); Assert.Equal(HttpStatusCode.OK, interactions.StatusCode);
        var text = await interactions.Content.ReadAsStringAsync(); var page = (await interactions.Content.ReadFromJsonAsync<PagedResult<InteractionView>>())!;
        foreach (var kind in new[] { "INTRODUCTION", "CONNECTION_REQUEST", "MEETING_EVENT", "CONNECTION_OUTCOME", "OUTCOME_CONFIRMATION" })
            Assert.Contains(page.Items, x => x.Kind == kind);
        foreach (var marker in new[] { "private-summary-marker", "private-comment-marker", "private-meeting-marker", "private-chat-marker", "private-introduction-marker" })
            Assert.DoesNotContain(marker, text);
        Assert.Empty((await stranger.GetFromJsonAsync<PagedResult<InteractionView>>($"{Root(third)}/interactions"))!.Items);
        Assert.Equal(before, await Counts(f)); Assert.Contains(f.Sql.Commands, x => x.Contains("UNION ALL", StringComparison.Ordinal));
    }


    [Fact]
    public async Task BusinessCard_Qr_FullFlow_IssueResolveRevoke_NoSideEffects()
    {
        var clock = new Clock(); await using var f = Factory(clock); await f.InitializeAsync(); var p = await Setup(f, false);
        using var a = Client(f, p.A, p.OwnerA); using var b = Client(f, p.B, p.OwnerB); using var anonymous = f.CreateClient();
        var issued = await Issue(b, p.B, clock.UtcNow.AddHours(1));
        await f.InspectAsync(async db =>
        {
            var card = await db.BusinessCards.SingleAsync();
            Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(issued.QrToken)), card.QrTokenHash);
            Assert.False(card.QrTokenHash.SequenceEqual(Encoding.UTF8.GetBytes(issued.QrToken)));
            Assert.All(await db.Outbox.ToListAsync(), x =>
            {
                Assert.DoesNotContain(issued.QrToken, x.Payload); Assert.DoesNotContain(Convert.ToBase64String(card.QrTokenHash), x.Payload);
            });
            Assert.Empty(await db.Connections.ToListAsync()); Assert.Empty(await db.Meetings.ToListAsync()); Assert.Empty(await db.ConnectionOutcomes.ToListAsync());
        });
        var before = await Counts(f);
        using var resolved = await anonymous.PostAsJsonAsync("/api/b2b/business-cards/resolve", new { qrToken = issued.QrToken });
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        var projection = (await resolved.Content.ReadFromJsonAsync<BusinessCardQrView>())!;
        Assert.Equal(issued.Card.BusinessCardId, projection.BusinessCardId);
        var json = await resolved.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        Assert.Equal(new[] { "businessCardId", "companyDisplayName", "companyId", "displayName", "positionTitle" },
            document.RootElement.EnumerateObject().Select(x => x.Name).Order());
        foreach (var secret in new[] { issued.QrToken, "qrTokenHash", p.OwnerB.ToString(), "objectKey" }) Assert.DoesNotContain(secret, json);
        Assert.Equal(before, await Counts(f));
        var listed = await b.GetStringAsync($"{Root(p.B)}/business-cards");
        Assert.DoesNotContain(issued.QrToken, listed); Assert.DoesNotContain("qrTokenHash", listed);
        await Status(b, $"{Root(p.B)}/business-cards/connection-requests", new { qrToken = issued.QrToken, tenantId = p.Tenant }, HttpStatusCode.BadRequest);
        var request = await Post<ConnectionView>(a, $"{Root(p.A)}/business-cards/connection-requests", new { qrToken = issued.QrToken, tenantId = p.Tenant }, HttpStatusCode.OK);
        Assert.Equal("PENDING", request.Status); Assert.Null(request.ConnectedAt);
        await f.InspectAsync(async db =>
        {
            var context = await db.ConnectionContexts.SingleAsync(); Assert.Equal("DIRECT", context.SourceType); Assert.Null(context.SourceRefId);
            Assert.Empty(await db.Meetings.ToListAsync()); Assert.Empty(await db.ConnectionOutcomes.ToListAsync());
        });
        var scanBefore = await Counts(f); await Resolve(a, issued.QrToken); Assert.Equal(scanBefore, await Counts(f));
        await Post<BusinessCardView>(b, $"{Root(p.B)}/business-cards/{issued.Card.BusinessCardId}/revoke", new { }, HttpStatusCode.OK);
        await Status(anonymous, "/api/b2b/business-cards/resolve", new { qrToken = issued.QrToken }, HttpStatusCode.NotFound);
        var expiring = await Issue(b, p.B, clock.UtcNow.AddMinutes(1));
        await Resolve(anonymous, expiring.QrToken); clock.UtcNow = clock.UtcNow.AddMinutes(1);
        await Status(anonymous, "/api/b2b/business-cards/resolve", new { qrToken = expiring.QrToken }, HttpStatusCode.NotFound);
    }

    private sealed class Clock : IClock { public DateTimeOffset UtcNow { get; set; } = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero); }
    private sealed record Pair(Guid A, Guid B, Guid Tenant, Guid OwnerA, Guid OwnerB, Guid? Connection);
    private static FoundationFactory Factory(Clock? clock = null) => new(clock ?? new Clock(), verifiedMeetingAccounts: true);
    private static async Task<Pair> Setup(FoundationFactory f, bool connected = true)
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var tenant = Guid.NewGuid(); var ownerA = Guid.NewGuid(); var ownerB = Guid.NewGuid();
        f.Meetings.Accounts[ownerA] = a; f.Meetings.Accounts[ownerB] = b;
        await f.SendAsync(FoundationFactory.Company(a, "Company A")); await f.SendAsync(FoundationFactory.Company(b, "Company B"));
        await f.SendAsync(FoundationFactory.Membership(tenant, a)); await f.SendAsync(FoundationFactory.Membership(tenant, b));
        Guid? connectionId = null;
        if (connected)
        {
            var connection = Connection.Request(a, b, DateTimeOffset.UtcNow); connection.Transition(b, "CONNECTED", 0, DateTimeOffset.UtcNow);
            connectionId = connection.ConnectionId;
            await f.InspectAsync(async db => { db.Connections.Add(connection); await db.SaveChangesAsync(); });
        }
        return new(a, b, tenant, ownerA, ownerB, connectionId);
    }
    private static HttpClient Client(FoundationFactory f, Guid company, Guid account, string role = "BUSINESS_OWNER")
    {
        var client = f.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            FoundationFactory.Token(company, accountId: account, role: role, tenantId: role == "BUSINESS_OWNER" ? null : Guid.NewGuid(), staffPermission: true));
        return client;
    }
    private static string Root(Guid company) => $"/api/companies/{company}/b2b";
    private static async Task<T> Post<T>(HttpClient client, string path, object body, HttpStatusCode expected = HttpStatusCode.Created)
    {
        using var response = await client.PostAsJsonAsync(path, body); Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    private static async Task Status(HttpClient client, string path, object body, HttpStatusCode expected)
    {
        using var response = await client.PostAsJsonAsync(path, body); Assert.Equal(expected, response.StatusCode);
    }
    private static Task<OutcomeView> Report(HttpClient client, Pair p, string type = "FOLLOW_UP", string? summary = "private-summary-marker") =>
        Post<OutcomeView>(client, $"{Root(p.A)}/connections/{p.Connection}/outcomes", new { outcomeType = type, summary });
    private static Task<IssuedBusinessCardView> Issue(HttpClient client, Guid company, DateTimeOffset? expires = null) =>
        Post<IssuedBusinessCardView>(client, $"{Root(company)}/business-cards", new { displayName = " Owner ", positionTitle = " Director ", expiresAt = expires });
    private static Task<BusinessCardQrView> Resolve(HttpClient client, string token, Guid? tenant = null) =>
        Post<BusinessCardQrView>(client, "/api/b2b/business-cards/resolve", new { qrToken = token, tenantId = tenant }, HttpStatusCode.OK);
    private static async Task<int[]> Counts(FoundationFactory f)
    {
        int[] result = [];
        await f.InspectAsync(async db => result = [await db.Connections.CountAsync(), await db.ConnectionContexts.CountAsync(),
            await db.ConnectionHistories.CountAsync(), await db.Meetings.CountAsync(), await db.ConnectionOutcomes.CountAsync(),
            await db.OutcomeConfirmations.CountAsync(), await db.BusinessIntroductions.CountAsync(), await db.Outbox.CountAsync()]);
        return result;
    }

}
