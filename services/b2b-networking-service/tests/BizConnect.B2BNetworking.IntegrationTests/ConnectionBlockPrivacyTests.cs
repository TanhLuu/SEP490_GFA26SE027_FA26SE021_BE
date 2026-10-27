using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Meetings;
using BizConnect.B2BNetworking.Application.Messaging;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Application.MembershipBenefits;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Integration;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class ConnectionBlockPrivacyTests
{
    private sealed class Clock : IClock
    {
        private DateTimeOffset now = DateTimeOffset.UtcNow;
        public TimeSpan AdvancePerRead { get; set; }
        public DateTimeOffset UtcNow { get { var value = now; now += AdvancePerRead; return value; } set => now = value; }
    }
    private sealed record Pair(Guid A, Guid B, Guid AccountA, Guid AccountB, Guid Tenant, Guid Connection);
    private static string Root(Guid company) => $"/api/companies/{company}/b2b/connections";
    private static HttpClient Client(FoundationFactory f, Guid company, Guid account)
    {
        var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company, accountId: account));
        return client;
    }
    private static async Task<Pair> Seed(FoundationFactory f, Clock clock)
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var accountA = Guid.NewGuid(); var accountB = Guid.NewGuid(); var tenant = Guid.NewGuid();
        await f.SendAsync(FoundationFactory.Company(a, "Alpha")); await f.SendAsync(FoundationFactory.Company(b, "Beta"));
        await f.SendAsync(FoundationFactory.Membership(tenant, a)); await f.SendAsync(FoundationFactory.Membership(tenant, b));
        var connection = Connection.Request(a, b, clock.UtcNow); connection.Transition(b, "CONNECTED", 0, clock.UtcNow);
        await f.InspectAsync(async db =>
        {
            db.Connections.Add(connection);
            var conversation = Conversation.Open(connection, a, clock.UtcNow);
            db.Conversations.Add(conversation);
            db.Messages.Add(Message.Send(conversation.ConversationId, accountA, a, "TEXT", "Existing private message", 0, 4000, clock.UtcNow));
            db.ConnectionContexts.Add(ConnectionContext.Create(connection.ConnectionId, tenant, "DIRECT", null, clock.UtcNow));
            db.ConnectionHistories.Add(ConnectionHistory.Create(connection.ConnectionId, null, ConnectionStatus.PENDING, accountA, "An invitation", clock.UtcNow));
            db.ConnectionHistories.Add(ConnectionHistory.Create(connection.ConnectionId, ConnectionStatus.PENDING, ConnectionStatus.CONNECTED, accountB, null, clock.UtcNow));
            await db.SaveChangesAsync();
        });
        return new(a, b, accountA, accountB, tenant, connection.ConnectionId);
    }


    [Fact]
    public async Task OtherPartyCannotProbeBlockViaMutationsAndUnblockDoesNotRevealPrivateTimeline()
    {
        var clock = new Clock(); await using var f = new FoundationFactory(clock); await f.InitializeAsync(); var pair = await Seed(f, clock);
        using var a = Client(f, pair.A, pair.AccountA); using var b = Client(f, pair.B, pair.AccountB);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/block", new { expectedVersion = 1 })).StatusCode);
        foreach (var action in new[] { "accept", "decline", "withdraw", "close", "block", "unblock" })
        {
            using var denied = await b.PostAsJsonAsync($"{Root(pair.B)}/{pair.Connection}/{action}", new { expectedVersion = 2 });
            Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
            using var error = JsonDocument.Parse(await denied.Content.ReadAsStringAsync());
            Assert.Equal("CONNECTION_UNAVAILABLE", error.RootElement.GetProperty("code").GetString());
        }
        using var request = await b.PostAsJsonAsync(Root(pair.B), new { targetCompanyId = pair.A, tenantId = pair.Tenant, sourceType = "DIRECT" });
        Assert.Equal(HttpStatusCode.Conflict, request.StatusCode);
        Assert.Contains("CONNECTION_UNAVAILABLE", await request.Content.ReadAsStringAsync());
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        clock.AdvancePerRead = TimeSpan.FromMilliseconds(1);
        using var restored = await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/unblock", new { expectedVersion = 2 });
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        Assert.Equal("CLOSED", (await restored.Content.ReadFromJsonAsync<ConnectionView>())!.Status);
        var detail = (await b.GetFromJsonAsync<ConnectionDetailView>($"{Root(pair.B)}/{pair.Connection}"))!;
        Assert.Equal("CLOSED", detail.Connection.Status);
        Assert.Null(detail.Connection.ClosedAt);
        Assert.Null(detail.Connection.BlockedByCompanyId);
        var list = (await b.GetFromJsonAsync<PagedResult<ConnectionView>>(Root(pair.B) + "?messaging=true"))!;
        Assert.Null(Assert.Single(list.Items).ClosedAt);
        var conversation = (await b.GetFromJsonAsync<ConversationView>($"{Root(pair.B)}/{pair.Connection}/conversation"))!;
        Assert.Equal("CLOSED", conversation.Status);
        var messagePath = $"/api/companies/{pair.B}/b2b/conversations/{conversation.ConversationId}/messages";
        var messages = (await b.GetFromJsonAsync<PagedResult<MessageView>>(messagePath))!;
        Assert.Equal("Existing private message", Assert.Single(messages.Items).Content);
        Assert.Equal(HttpStatusCode.Conflict, (await b.PostAsJsonAsync(messagePath, new { messageType = "TEXT", content = "Cannot send yet" })).StatusCode);
        await f.InspectAsync(async db =>
        {
            Assert.Equal(4, await db.ConnectionHistories.CountAsync());
            Assert.Contains(await db.Outbox.ToListAsync(), x => x.EventType == "BizConnect.B2BNetworking.ConnectionUnblocked.v1");
            Assert.DoesNotContain(await db.Outbox.ToListAsync(), x => x.EventType == "BizConnect.B2BNetworking.ConnectionClosed.v1");
        });
    }

    private sealed class Capture : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) { Calls++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)); }
    }
    private sealed class TestBenefits : IMemberBenefitBoundary
    {
        public bool Allowed { get; set; } = true;
        public Task<MemberBenefitResult> ConsumeAsync(MemberBenefitRequest request, CancellationToken ct) =>
            Task.FromResult(new MemberBenefitResult(Allowed, null, 0, null, null));
        public Task ReleaseAsync(MemberBenefitRequest request, CancellationToken ct) => Task.CompletedTask;
        public Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Representatives : ICompanyRepresentativeDirectory
    {
        public Task<IReadOnlyList<CompanyRepresentative>> GetAsync(Guid company, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CompanyRepresentative>>([new(company, Guid.NewGuid(), "Representative")]);
    }
    private sealed class EnvironmentStub : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
