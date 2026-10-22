using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Integration;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class PackageAccessTests
{
    [Fact]
    public async Task HttpPipeline_DeniesBeforeHandler_WhenPackageDisabledOrUnavailable()
    {
        await using var host = new FoundationFactory(); await host.InitializeAsync();
        var company = Guid.NewGuid();
        await host.SendAsync(FoundationFactory.Company(company));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company));
        var route = $"/api/companies/{company}/b2b/connections";
        host.Packages.Enabled = false;
        using var denied = await client.GetAsync(route);
        Assert.True(denied.StatusCode == HttpStatusCode.Forbidden, await denied.Content.ReadAsStringAsync());
        host.Packages.Unavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(route)).StatusCode);
    }

    [Fact]
    public async Task DirectConnection_UsesItsOwnTenant_NotAnotherEntitledMembership_AndRejectsExpiredSnapshots()
    {
        await using var host = new FoundationFactory(); await host.InitializeAsync();
        var owner = Guid.NewGuid(); var peer = Guid.NewGuid(); var enabled = Guid.NewGuid(); var disabled = Guid.NewGuid();
        foreach (var company in new[] { owner, peer })
        {
            await host.SendAsync(FoundationFactory.Company(company));
            await host.SendAsync(FoundationFactory.Membership(enabled, company));
            await host.SendAsync(FoundationFactory.Membership(disabled, company));
        }
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["B2BAuthorities:platform-tenant-service:BaseUrl"] = "https://platform.test/",
            ["B2BAuthorities:platform-tenant-service:AllowedAuthority"] = "platform.test",
            ["B2BServiceAuthentication:Issuer"] = "package-test", ["B2BServiceAuthentication:KeyId"] = "package-test",
            ["B2BServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        var upstream = new Platform(enabled); using var http = new HttpClient(upstream);
        var connection = Connection.Request(owner, peer, DateTimeOffset.UtcNow);
        connection.Transition(peer, "CONNECTED", 0, DateTimeOffset.UtcNow);
        var conversation = Conversation.Open(connection, owner, DateTimeOffset.UtcNow);
        var authority = new Authority();
        await host.InspectAsync(async db => {
            db.Connections.Add(connection);
            db.Conversations.Add(conversation);
            db.ConnectionContexts.Add(ConnectionContext.Create(connection.ConnectionId, disabled, "DIRECT", null, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
            var policy = new B2BPackageAccess(db, new PrivateAuthorityClient(http, config), new Actor(owner), authority);
            // Relationship metadata remains visible after losing package access; messages
            // still resolve the connection's own tenant and require its live entitlement.
            await policy.RequireAsync(new GetConnectionQuery(owner, connection.ConnectionId), default);
            Assert.Empty(upstream.Tenants);
            Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => policy.RequireConversationAsync(owner, conversation.ConversationId, default))).Status);
            Assert.Equal([disabled], upstream.Tenants);
            upstream.Tenants.Clear();
            await policy.RequireAsync(new RequestConnectionCommand(owner, peer, enabled, "DIRECT"), default);
            Assert.Equal([enabled], upstream.Tenants);
            upstream.Expired = true;
            Assert.Equal(503, (await Assert.ThrowsAsync<RequestFailure>(() => policy.RequireAsync(new RequestConnectionCommand(owner, peer, enabled, "DIRECT"), default))).Status);
            upstream.Expired = false; authority.Active = false;
            Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => policy.RequireAsync(new GetConnectionsQuery(owner), default))).Status);
        });
    }

    private sealed record Actor(Guid Company) : ICurrentActor
    {
        public Guid? AccountId => Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        public Guid? CompanyId => Company;
        public Guid? TenantId => null;
        public string? Role => "BUSINESS_OWNER";
        public string? ScopeType => "COMPANY";
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
    private sealed class Authority : ICompanyAuthority
    {
        public bool Active { get; set; } = true;
        public Task<bool> RefreshAsync(Guid company, CancellationToken ct) => Task.FromResult(Active);
        public Task RefreshDirectoryAsync(CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Platform(Guid enabled) : HttpMessageHandler
    {
        public List<Guid> Tenants { get; } = [];
        public bool Expired { get; set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("platform.test", request.RequestUri!.Host);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            var tenant = Guid.Parse(request.RequestUri.Segments[^2].TrimEnd('/')); Tenants.Add(tenant);
            var at = DateTimeOffset.UtcNow.AddSeconds(Expired ? -20 : 0);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                tenantId = tenant, code = "B2B_NETWORKING", isEnabled = tenant == enabled, evaluatedAt = at, validUntil = at.AddSeconds(10)
            }) });
        }
    }
}
