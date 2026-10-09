using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.API.Controllers;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Opportunities;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class NetworkingTests
{
    [Fact]
    public async Task Introduction_AndConnection_FullFlow()
    {
        await using var f = Factory(); await f.InitializeAsync();
        var t = Guid.NewGuid(); var t2 = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); var third = Guid.NewGuid();
        await Seed(f, t, a, b, third); await Seed(f, t2, a, b);
        using var admin = Manager(f, t); using var from = Business(f, a); using var to = Business(f, b); using var stranger = Business(f, third);
        var introduction = await Send(admin, t, a, b);
        var sent = await admin.GetFromJsonAsync<PagedResult<IntroductionView>>(Assoc(t) + "?page=1&pageSize=1&status=SENT");
        Assert.Equal(introduction.IntroductionId, Assert.Single(sent!.Items).IntroductionId);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Assoc(t2))).StatusCode);
        using var otherAdmin = Manager(f, t2);
        Assert.Empty((await otherAdmin.GetFromJsonAsync<PagedResult<IntroductionView>>(Assoc(t2)))!.Items);
        Assert.Equal(HttpStatusCode.Forbidden, (await from.GetAsync(Assoc(t))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(Assoc(t) + "?status=INVENTED")).StatusCode);
        Assert.Equal("ASSOCIATION", introduction.IntroducerType); Assert.Equal(t, introduction.IntroducerId);
        Assert.Equal("ACCEPTED", (await Read<IntroductionView>(await to.PostAsync(Intros(b) + "/" + introduction.IntroductionId + "/accept", null))).Status);
        await f.InspectAsync(async db => Assert.Empty(await db.Connections.ToListAsync()));
        f.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await Request(from, a, b, t, "INTRODUCTION", introduction.IntroductionId)).StatusCode);
        f.Sql.FailOutboxWrites = false;
        await f.InspectAsync(async db =>
        {
            Assert.Empty(await db.Connections.ToListAsync()); Assert.Empty(await db.ConnectionContexts.ToListAsync()); Assert.Empty(await db.ConnectionHistories.ToListAsync());
            Assert.Equal(2, await db.Outbox.CountAsync());
        });
        var connection = await Read<ConnectionView>(await Request(from, a, b, t, "INTRODUCTION", introduction.IntroductionId));
        Assert.Equal("PENDING", connection.Status); Assert.Equal(0, connection.Version);
        var pair = CompanyPair.Create(a, b);
        Assert.Equal(pair.CompanyAId, connection.CompanyAId); Assert.Equal(pair.CompanyBId, connection.CompanyBId);
        Assert.Equal(HttpStatusCode.Forbidden, (await Change(from, a, connection, "accept", 0)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Change(stranger, third, connection, "accept", 0)).StatusCode);
        connection = await Read<ConnectionView>(await Change(to, b, connection, "accept", 0));
        Assert.Equal("CONNECTED", connection.Status); Assert.Equal(1, connection.Version);
        var reused = await Read<ConnectionView>(await Request(to, b, a, t2));
        Assert.Equal(connection, reused);
        Assert.Equal(HttpStatusCode.Forbidden, (await Request(from, a, b, Guid.NewGuid())).StatusCode);
        var need = await Read<BusinessNeedView>(await to.PostAsJsonAsync($"/api/companies/{b}/b2b/needs",
            new BusinessNeedInput("Need context", "Description", "BUY", "ASSOCIATION_SCOPED", AssociationScopeTenantIds: [t])), HttpStatusCode.Created);
        await Read<BusinessNeedView>(await to.PostAsJsonAsync($"/api/companies/{b}/b2b/needs/{need.BusinessNeedId}/activate", new BusinessNeedVersionInput(0)));
        Assert.Equal(connection, await Read<ConnectionView>(await Request(from, a, b, t, "BUSINESS_NEED", need.BusinessNeedId)));
        Assert.Equal(HttpStatusCode.NotFound, (await Request(to, b, a, t, "BUSINESS_NEED", need.BusinessNeedId)).StatusCode);
        var opportunity = await Read<TradeOpportunityView>(await admin.PostAsJsonAsync($"/api/tenants/{t}/b2b/opportunities",
            new TradeOpportunityInput("Opportunity context", "Description", "OTHER", "MEMBERS_ONLY")), HttpStatusCode.Created);
        await Read<TradeOpportunityView>(await admin.PostAsync($"/api/tenants/{t}/b2b/opportunities/{opportunity.TradeOpportunityId}/open", null));
        Assert.Equal(connection, await Read<ConnectionView>(await Request(from, a, b, t, "TRADE_OPPORTUNITY", opportunity.TradeOpportunityId)));
        var eventDenied = await Request(from, a, b, t, "EVENT", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, eventDenied.StatusCode);
        Assert.Contains("EVENT_CONNECTION_CONTEXT_VERIFICATION_DEFERRED", await eventDenied.Content.ReadAsStringAsync());
        foreach (var invented in new[] { "AI", "QR" })
            Assert.Equal(HttpStatusCode.BadRequest, (await Request(from, a, b, t, invented, Guid.NewGuid())).StatusCode);
        await f.InspectAsync(async db =>
        {
            Assert.Single(await db.Connections.ToListAsync()); Assert.Equal(4, await db.ConnectionContexts.CountAsync());
            Assert.Equal(2, await db.ConnectionHistories.CountAsync()); Assert.Empty(await db.Conversations.ToListAsync());
        });
        Assert.Equal(HttpStatusCode.Conflict, (await Change(from, a, connection, "close", 0)).StatusCode);
        connection = await Read<ConnectionView>(await Change(from, a, connection, "close", 1));
        Assert.Equal("CLOSED", connection.Status); Assert.Equal(2, connection.Version);
        Assert.Equal(HttpStatusCode.Conflict, (await Request(to, b, a, t)).StatusCode);
        var another = await Read<ConnectionView>(await Request(from, a, third, t));
        Assert.Equal("BLOCKED", (await Read<ConnectionView>(await Change(from, a, another, "block", 0))).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await Request(from, a, third, t)).StatusCode);
        await f.InspectAsync(async db =>
        {
            Assert.Equal(5, await db.ConnectionHistories.CountAsync());
            Assert.Equal(11, await db.Outbox.CountAsync()); Assert.Empty(await db.Conversations.ToListAsync());
        });
    }


    private static FoundationFactory Factory(bool feature = false, bool events = false) => new(new Clock(), true, feature, events);
    private static async Task Seed(FoundationFactory f, Guid tenant, params Guid[] companies)
    { foreach (var c in companies) { await f.SendAsync(FoundationFactory.Company(c)); await f.SendAsync(FoundationFactory.Membership(tenant, c)); } }
    private static HttpClient Business(FoundationFactory f, Guid company)
    { var client = f.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company)); return client; }
    private static HttpClient Manager(FoundationFactory f, Guid tenant, string role = "ASSOCIATION_ADMIN", bool permission = false)
    { var client = f.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(Guid.NewGuid(), role: role, tenantId: tenant, staffPermission: permission)); return client; }
    private static string Assoc(Guid t) => $"/api/tenants/{t}/b2b/introductions";
    private static string Intros(Guid c) => $"/api/companies/{c}/b2b/introductions";
    private static string Conns(Guid c) => $"/api/companies/{c}/b2b/connections";
    private static string Interactions(Guid c) => $"/api/companies/{c}/b2b/interactions";
    private static Task<IntroductionView> Send(HttpClient admin, Guid tenant, Guid a, Guid b) =>
        SendCore(admin, tenant, new IntroductionInput(a, b, Message: " Public message "));
    private static async Task<IntroductionView> SendCore(HttpClient admin, Guid tenant, IntroductionInput input) =>
        await Read<IntroductionView>(await admin.PostAsJsonAsync(Assoc(tenant), input), HttpStatusCode.Created);
    private static Task<HttpResponseMessage> Request(HttpClient client, Guid from, Guid target, Guid tenant,
        string source = "DIRECT", Guid? reference = null, string? reason = null) =>
        client.PostAsJsonAsync(Conns(from), new ConnectionRequestInput(target, tenant, source, reference, reason));
    private static Task<HttpResponseMessage> Change(HttpClient client, Guid company, ConnectionView c, string action, long version) =>
        client.PostAsJsonAsync(Conns(company) + "/" + c.ConnectionId + "/" + action, new ConnectionTransitionInput(version, " Human reason "));
    private static async Task<T> Read<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    { Assert.Equal(expected, response.StatusCode); return (await response.Content.ReadFromJsonAsync<T>())!; }
    private sealed class Clock : IClock
    { public DateTimeOffset UtcNow => new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero); }
}
