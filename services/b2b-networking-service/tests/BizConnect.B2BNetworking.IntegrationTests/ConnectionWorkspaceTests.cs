using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Integration;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class ConnectionWorkspaceTests
{
    [Fact]
    public async Task RelationshipMetadataRemainsReadableWithoutMembershipButWritesAndForeignCompaniesStayBlocked()
    {
        await using var f = new FoundationFactory(); await f.InitializeAsync();
        var own = Guid.NewGuid(); var pending = Connection.Request(Guid.NewGuid(), own, DateTimeOffset.UtcNow); var connection = pending.ConnectionId;
        await f.InspectAsync(async db =>
        {
            db.Connections.Add(pending); await db.SaveChangesAsync();
            var gate = new B2BPackageAccess(db, null!, new Actor(own), new Authority());
            await gate.RequireAsync(new GetConnectionsQuery(own), default);
            await gate.RequireAsync(new GetConnectionQuery(own, connection), default);
            var foreign = await Assert.ThrowsAsync<RequestFailure>(() => gate.RequireAsync(new GetConnectionsQuery(Guid.NewGuid()), default));
            Assert.Equal("COMPANY_CONTEXT_MISMATCH", foreign.Code);
            var write = await Assert.ThrowsAsync<RequestFailure>(() => gate.RequireAsync(new AcceptConnectionCommand(own, connection, 0), default));
            Assert.Equal(403, write.Status);
            var discovery = await Assert.ThrowsAsync<RequestFailure>(() => gate.RequireAsync(new SearchCompaniesQuery(Guid.NewGuid()), default));
            Assert.Equal("ACTIVE_MEMBERSHIP_REQUIRED", discovery.Code);
        });
    }

    private sealed record Actor(Guid Own) : ICurrentActor
    {
        public Guid? AccountId => Guid.Parse("10000000-0000-4000-8000-000000000001");
        public string? Role => "BUSINESS_OWNER";
        public string? ScopeType => "COMPANY";
        public Guid? TenantId => null;
        public Guid? CompanyId => Own;
        public IReadOnlySet<string> Permissions => new HashSet<string>();
    }
    private sealed class Authority : ICompanyAuthority
    {
        public Task<bool> RefreshAsync(Guid company, CancellationToken ct) => Task.FromResult(true);
        public Task RefreshDirectoryAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [Fact]
    public async Task DiscoveryExcludesSelfBeforePagingAndDisclosesOnlyOwnPairState()
    {
        await using var f = new FoundationFactory(); await f.InitializeAsync();
        var own = Guid.NewGuid(); var partner = Guid.NewGuid(); var outsider = Guid.NewGuid(); var tenant = Guid.NewGuid();
        foreach (var id in new[] { own, partner, outsider })
        {
            await f.SendAsync(FoundationFactory.Company(id, id == own ? "A Self" : id == partner ? "B Partner" : "C Other"));
            await f.SendAsync(FoundationFactory.Membership(tenant, id));
        }
        var pending = Connection.Request(partner, own, DateTimeOffset.UtcNow);
        await f.InspectAsync(async db => { db.Connections.Add(pending); db.Connections.Add(Connection.Request(partner, outsider, DateTimeOffset.UtcNow)); await db.SaveChangesAsync(); });
        using var client = Client(f, own);
        var page = await client.GetFromJsonAsync<PagedResult<CompanyView>>($"/api/tenants/{tenant}/b2b/companies?pageSize=1");
        Assert.Equal(2, page!.TotalCount);
        var row = Assert.Single(page.Items); Assert.Equal(partner, row.CompanyId);
        Assert.Equal(pending.ConnectionId, row.Connection!.ConnectionId); Assert.True(row.Connection.IsIncoming);
        var other = await client.GetFromJsonAsync<CompanyView>($"/api/tenants/{tenant}/b2b/companies/{outsider}");
        Assert.Null(other!.Connection);
    }

    [Fact]
    public async Task ContactsAndMessageInboxAreFilteredBeforePagingAndKeepParticipantBoundary()
    {
        await using var f = new FoundationFactory(); await f.InitializeAsync();
        var own = Guid.NewGuid(); var tenant = Guid.NewGuid(); var anotherTenant = Guid.NewGuid(); var stranger = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow; var industry = Guid.NewGuid();
        var connected = new List<Connection>();
        foreach (var name in new[] { "Alpha", "Beta", "Gamma", "Pending", "Closed" })
        {
            var partner = Guid.NewGuid(); await f.SendAsync(FoundationFactory.Company(partner, name));
            var connection = Connection.Request(partner, own, now);
            if (name != "Pending") connection.Transition(own, "CONNECTED", 0, now);
            var conversation = name == "Closed" ? Conversation.Open(connection, own, now) : null;
            if (name == "Closed") connection.Transition(own, "CLOSED", 1, now);
            await f.InspectAsync(async db =>
            {
                db.Connections.Add(connection);
                if (conversation is not null) { conversation.Close(); db.Conversations.Add(conversation); }
                db.ConnectionContexts.Add(ConnectionContext.Create(connection.ConnectionId, name == "Gamma" ? anotherTenant : tenant, "DIRECT", null, now));
                db.Industries.Add(new CompanyIndustryProjection { CompanyId = partner, IndustryId = industry, IndustryName = "Packaging" });
                db.ConnectionHistories.Add(ConnectionHistory.Create(connection.ConnectionId, null, "PENDING", Guid.NewGuid(), "A useful invitation", now));
                await db.SaveChangesAsync();
            });
            connected.Add(connection);
        }
        using var client = Client(f, own);
        var root = $"/api/companies/{own}/b2b/connections";
        var contacts = await client.GetFromJsonAsync<PagedResult<ConnectionView>>(root + $"?status=CONNECTED&tenantId={tenant}&pageSize=1&keyword=packaging");
        Assert.Equal(2, contacts!.TotalCount); Assert.Single(contacts.Items);
        Assert.All(contacts.Items, x => { Assert.Equal("CONNECTED", x.Status); Assert.Contains(tenant, x.TenantIds!); Assert.Single(x.PartnerIndustries!); Assert.Equal("A useful invitation", x.RequestMessage); });
        var search = await client.GetFromJsonAsync<PagedResult<ConnectionView>>(root + "?status=CONNECTED&keyword=Beta&pageSize=1");
        Assert.Equal(connected[1].ConnectionId, Assert.Single(search!.Items).ConnectionId);
        var history = await client.GetFromJsonAsync<PagedResult<ConnectionView>>(root + "?messaging=true");
        Assert.Equal(4, history!.TotalCount);
        Assert.Contains(history.Items, x => x.Status == "CLOSED");
        Assert.DoesNotContain(history.Items, x => x.Status == "PENDING");
        using var foreign = Client(f, stranger);
        Assert.Equal(HttpStatusCode.Forbidden, (await foreign.GetAsync(root)).StatusCode);
        var ownEmpty = await foreign.GetFromJsonAsync<PagedResult<ConnectionView>>($"/api/companies/{stranger}/b2b/connections?messaging=true");
        Assert.Empty(ownEmpty!.Items);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(root + "?messaging=true&status=CONNECTED")).StatusCode);
    }

    [Fact]
    public async Task BlockingBeforeFirstMessageStillKeepsBothSidesInInbox()
    {
        await using var f = new FoundationFactory(); await f.InitializeAsync();
        var own = Guid.NewGuid(); var other = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        var connection = Connection.Request(own, other, now);
        connection.Transition(other, "CONNECTED", 0, now);
        connection.Transition(own, "BLOCKED", 1, now.AddMinutes(1));
        await f.InspectAsync(async db => { db.Connections.Add(connection); await db.SaveChangesAsync(); });
        using var a = Client(f, own); using var b = Client(f, other);
        var ownInbox = (await a.GetFromJsonAsync<PagedResult<ConnectionView>>($"/api/companies/{own}/b2b/connections?messaging=true"))!;
        Assert.Equal("BLOCKED", Assert.Single(ownInbox.Items).Status);
        var otherInbox = (await b.GetFromJsonAsync<PagedResult<ConnectionView>>($"/api/companies/{other}/b2b/connections?messaging=true"))!;
        Assert.Equal("UNAVAILABLE", Assert.Single(otherInbox.Items).Status);
        Assert.Null(otherInbox.Items[0].LastMessageAt);
    }

    private static HttpClient Client(FoundationFactory factory, Guid company)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company));
        return client;
    }
}
