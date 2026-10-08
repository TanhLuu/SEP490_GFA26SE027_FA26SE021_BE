using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Data;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests.PostgreSql;

public static class PostgresCases
{
    public static readonly DateTimeOffset Now = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);
    public sealed class Clock : IClock { public DateTimeOffset UtcNow { get; set; } = Now; }
    public sealed record World(Guid A, Guid B, Guid Other, Guid Tenant, Guid AccountA, Guid AccountB,
        BusinessNeed Need, TradeOpportunity Opportunity, Connection Connection);
    public static async Task<World> Seed(PostgresDatabase database, bool connected = false)
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var other = Guid.NewGuid(); var tenant = Guid.NewGuid();
        var accountA = Guid.NewGuid(); var accountB = Guid.NewGuid();
        await using var db = database.Context();
        foreach (var id in new[] { a, b, other })
        {
            db.Companies.Add(new() { CompanyId = id, DisplayName = "Verification Company", Description = "Directory context", ProfileVisibility = "PUBLIC", Status = "ACTIVE", SourceVersion = 10, UpdatedAt = Now });
            db.Memberships.Add(new() { MembershipId = Guid.NewGuid(), CompanyId = id, TenantId = tenant, Status = "ACTIVE", SourceVersion = 10, UpdatedAt = Now });
        }
        var need = BusinessNeed.Create(a, accountA, new("Verification Need", "Subject context", "BUY", "ASSOCIATION_SCOPED"), [tenant], Now); need.Activate(0, Now);
        var opportunity = TradeOpportunity.Create(tenant, accountA, new("Verification Opportunity", "Subject context", "OTHER", null, "MEMBERS_ONLY"), [], Now); opportunity.Open(Now);
        var cn = Connection.Request(a, b, Now); if (connected) cn.Transition(b, "CONNECTED", 0, Now);
        db.BusinessNeeds.Add(need); db.TradeOpportunities.Add(opportunity); db.Connections.Add(cn);
        await db.SaveChangesAsync(); return new(a, b, other, tenant, accountA, accountB, need, opportunity, cn);
    }
    public static FoundationFactory Factory(PostgresDatabase database, World world, IInterceptor? interceptor = null, Clock? clock = null)
    {
        var f = new FoundationFactory(clock ?? new Clock(), associationTestBoundary: true, verifiedMeetingAccounts: true,
            postgresConnectionString: database.ConnectionString, postgresInterceptors: interceptor is null ? [] : [interceptor]);
        f.Meetings.Accounts[world.AccountA] = world.A; f.Meetings.Accounts[world.AccountB] = world.B; return f;
    }
    public static HttpClient Client(FoundationFactory f, Guid company, Guid account, Guid? tenant = null, string role = "BUSINESS_OWNER")
    {
        var c = f.CreateClient(); c.Timeout = TimeSpan.FromSeconds(60);
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company, role: role, accountId: account, tenantId: tenant, staffPermission: true));
        return c;
    }
    public static string Root(Guid company) => $"/api/companies/{company}/b2b";
    public static string Opp(World w) => $"/api/tenants/{w.Tenant}/b2b/opportunities/{w.Opportunity.TradeOpportunityId}";
    public static async Task<T> Ok<T>(Task<HttpResponseMessage> task, HttpStatusCode status = HttpStatusCode.OK)
    {
        using var r = await task; Assert.Equal(status, r.StatusCode); return (await r.Content.ReadFromJsonAsync<T>())!;
    }
    public static async Task Race(SaveRaceGate gate, Task<HttpResponseMessage> a, Task<HttpResponseMessage> b, HttpStatusCode winner = HttpStatusCode.OK)
    {
        var results = await Task.WhenAll(a, b).WaitAsync(TimeSpan.FromSeconds(60));
        try
        {
            Assert.Equal(new[] { winner, HttpStatusCode.Conflict }.Order(), results.Select(x => x.StatusCode).Order());
            foreach (var r in results.Where(x => x.StatusCode == HttpStatusCode.Conflict))
            {
                var text = await r.Content.ReadAsStringAsync();
                foreach (var secret in new[] { "23505", "40001", "Npgsql", "IX_", "PK_", "stackTrace", "Password=" }) Assert.DoesNotContain(secret, text);
            }
            Assert.Equal(2, gate.BackendIds.Count); Assert.All(gate.Isolations, x => Assert.Equal(IsolationLevel.Serializable, x));
        }
        finally { foreach (var r in results) r.Dispose(); }
    }
    public static async Task<Meeting> Meeting(PostgresDatabase database, World w, bool twoRespondents = false)
    {
        var meeting = Domain.Meeting.Create(w.Connection.ConnectionId, w.AccountA, "Verification meeting", null, "OFFLINE", "Test room", null, Now.AddDays(1), Now.AddDays(1).AddHours(1), Now);
        await using var db = database.Context(); db.Meetings.Add(meeting);
        db.MeetingParticipants.Add(MeetingParticipant.Invite(meeting.MeetingId, w.A, w.AccountA, Now));
        db.MeetingParticipants.Add(MeetingParticipant.Invite(meeting.MeetingId, w.B, w.AccountB));
        if (twoRespondents) db.MeetingParticipants.Add(MeetingParticipant.Invite(meeting.MeetingId, w.B, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")));
        await db.SaveChangesAsync(); return meeting;
    }
}

