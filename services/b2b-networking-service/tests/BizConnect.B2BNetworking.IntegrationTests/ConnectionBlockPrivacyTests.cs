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
    public async Task BlockIsPrivateAcrossDetailListsFiltersDiscoveryAndBothHistories()
    {
        var clock = new Clock(); await using var f = new FoundationFactory(clock); await f.InitializeAsync(); var pair = await Seed(f, clock);
        using var a = Client(f, pair.A, pair.AccountA); using var b = Client(f, pair.B, pair.AccountB);
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        using var blocked = await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/block", new { expectedVersion = 1 });
        Assert.Equal(HttpStatusCode.OK, blocked.StatusCode);
        var own = (await blocked.Content.ReadFromJsonAsync<ConnectionView>())!;
        Assert.Equal("BLOCKED", own.Status); Assert.Equal(pair.A, own.BlockedByCompanyId); Assert.NotNull(own.ClosedAt);
        var path = $"{Root(pair.B)}/{pair.Connection}";
        var text = await b.GetStringAsync(path);
        using var body = JsonDocument.Parse(text);
        var connection = body.RootElement.GetProperty("connection");
        Assert.Equal("UNAVAILABLE", connection.GetProperty("status").GetString());
        Assert.False(connection.TryGetProperty("blockedByCompanyId", out _));
        Assert.Equal(JsonValueKind.Null, connection.GetProperty("closedAt").ValueKind);
        Assert.DoesNotContain("BLOCKED", text, StringComparison.Ordinal);
        foreach (var suffix in new[] { "?messaging=true", "?status=UNAVAILABLE" })
        {
            var list = (await b.GetFromJsonAsync<PagedResult<ConnectionView>>(Root(pair.B) + suffix))!;
            Assert.Equal("UNAVAILABLE", Assert.Single(list.Items).Status); Assert.Null(list.Items[0].BlockedByCompanyId);
            Assert.True(list.Items[0].LastMessageAt < clock.UtcNow);
        }
        var hiddenFilter = (await b.GetFromJsonAsync<PagedResult<ConnectionView>>(Root(pair.B) + "?status=BLOCKED"))!;
        Assert.Empty(hiddenFilter.Items); Assert.Equal(0, hiddenFilter.TotalCount);
        var ownFilter = (await a.GetFromJsonAsync<PagedResult<ConnectionView>>(Root(pair.A) + "?status=BLOCKED"))!;
        Assert.Equal("BLOCKED", Assert.Single(ownFilter.Items).Status);
        var company = (await b.GetFromJsonAsync<CompanyView>($"/api/tenants/{pair.Tenant}/b2b/companies/{pair.A}"))!;
        Assert.Equal("UNAVAILABLE", company.Connection!.Status);
        var directory = (await b.GetFromJsonAsync<PagedResult<CompanyView>>($"/api/tenants/{pair.Tenant}/b2b/companies"))!;
        Assert.Equal("UNAVAILABLE", Assert.Single(directory.Items).Connection!.Status);
        foreach (var reader in new[] { (a, pair.A), (b, pair.B) })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await reader.Item1.GetAsync($"{Root(reader.Item2)}/{pair.Connection}/history")).StatusCode);
            var chat = (await reader.Item1.GetFromJsonAsync<ConversationView>($"{Root(reader.Item2)}/{pair.Connection}/conversation"))!;
            var messagesPath = $"/api/companies/{reader.Item2}/b2b/conversations/{chat.ConversationId}/messages";
            Assert.Equal("Existing private message", Assert.Single((await reader.Item1.GetFromJsonAsync<PagedResult<MessageView>>(messagesPath))!.Items).Content);
            var rejected = await reader.Item1.PostAsJsonAsync(messagesPath, new { messageType = "TEXT", content = "Blocked send" });
            Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
            Assert.DoesNotContain("BLOCKED", await rejected.Content.ReadAsStringAsync());
            var interactions = await reader.Item1.GetStringAsync($"/api/companies/{reader.Item2}/b2b/interactions");
            Assert.DoesNotContain("BLOCKED", interactions, StringComparison.Ordinal);
        }
        await f.InspectAsync(async db => {
            Assert.Equal(3, await db.ConnectionHistories.CountAsync());
            var evidence = await new InsightsReader(db).EvidenceAsync(pair.Tenant, "connection-history", null, 100, default);
            Assert.Equal(2, evidence.Items.Count);
            Assert.DoesNotContain(evidence.Items, x => x.Action.Contains("BLOCKED", StringComparison.Ordinal));
        });
        var strangerCompany = Guid.NewGuid(); using var stranger = Client(f, strangerCompany, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{Root(strangerCompany)}/{pair.Connection}")).StatusCode);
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

    [Fact]
    public async Task UnblockClosesConnectionEvenWithoutPrivateTransitionHistory()
    {
        var clock = new Clock(); await using var f = new FoundationFactory(clock); await f.InitializeAsync(); var pair = await Seed(f, clock);
        // Legacy/incomplete data: block without a corresponding transition record.
        await f.InspectAsync(async db => { (await db.Connections.SingleAsync()).Transition(pair.A, "BLOCKED", 1, clock.UtcNow); await db.SaveChangesAsync(); });
        using var a = Client(f, pair.A, pair.AccountA);
        var response = await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/unblock", new { expectedVersion = 2 });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await f.InspectAsync(async db => Assert.Equal(ConnectionStatus.CLOSED, (await db.Connections.SingleAsync()).Status));
    }

    [Fact]
    public async Task OnlyUnblockerCanInviteImmediatelyAndChatWaitsForNewAcceptance()
    {
        var clock = new Clock(); await using var f = new FoundationFactory(clock, memberBenefits: new TestBenefits()); await f.InitializeAsync(); var pair = await Seed(f, clock);
        using var a = Client(f, pair.A, pair.AccountA); using var b = Client(f, pair.B, pair.AccountB);
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/block", new { expectedVersion = 1 })).StatusCode);
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/unblock", new { expectedVersion = 2 })).StatusCode);
        var incoming = new { targetCompanyId = pair.A, tenantId = pair.Tenant, sourceType = "DIRECT" };
        using var otherSide = await b.PostAsJsonAsync(Root(pair.B), incoming);
        Assert.Equal(HttpStatusCode.Conflict, otherSide.StatusCode);
        Assert.Equal("CONNECTION_RETRY_COOLDOWN", JsonDocument.Parse(await otherSide.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());
        using var request = await a.PostAsJsonAsync(Root(pair.A), new { targetCompanyId = pair.B, tenantId = pair.Tenant, sourceType = "DIRECT" });
        Assert.Equal(HttpStatusCode.OK, request.StatusCode);
        var pending = (await request.Content.ReadFromJsonAsync<ConnectionView>())!;
        Assert.Equal("PENDING", pending.Status); Assert.Equal(pair.Connection, pending.ConnectionId); Assert.Equal(4, pending.Version);
        var chat = (await a.GetFromJsonAsync<ConversationView>($"{Root(pair.A)}/{pair.Connection}/conversation"))!;
        Assert.Equal("CLOSED", chat.Status);
        var messagesPath = $"/api/companies/{pair.A}/b2b/conversations/{chat.ConversationId}/messages";
        Assert.Equal(HttpStatusCode.Conflict, (await a.PostAsJsonAsync(messagesPath, new { messageType = "TEXT", content = "Still waiting" })).StatusCode);
        var duplicate = await a.PostAsJsonAsync(Root(pair.A), new { targetCompanyId = pair.B, tenantId = pair.Tenant, sourceType = "DIRECT" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains("CONNECTION_PAIR_ALREADY_PENDING", await duplicate.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await b.PostAsJsonAsync($"{Root(pair.B)}/{pair.Connection}/accept", new { expectedVersion = 4 })).StatusCode);
        var reopened = (await a.GetFromJsonAsync<ConversationView>($"{Root(pair.A)}/{pair.Connection}/conversation"))!;
        Assert.Equal(chat.ConversationId, reopened.ConversationId); Assert.Equal("ACTIVE", reopened.Status);
        var oldMessages = (await a.GetFromJsonAsync<PagedResult<MessageView>>(messagesPath))!;
        Assert.Equal("Existing private message", Assert.Single(oldMessages.Items).Content);
        Assert.Equal(HttpStatusCode.Created, (await a.PostAsJsonAsync(messagesPath, new { messageType = "TEXT", content = "Accepted again" })).StatusCode);
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/close", new { expectedVersion = 5 })).StatusCode);
        var afterNormalClose = await a.PostAsJsonAsync(Root(pair.A), new { targetCompanyId = pair.B, tenantId = pair.Tenant, sourceType = "DIRECT" });
        Assert.Equal(HttpStatusCode.Conflict, afterNormalClose.StatusCode);
        Assert.Contains("CONNECTION_RETRY_COOLDOWN", await afterNormalClose.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("withdraw")]
    [InlineData("decline")]
    public async Task UnblockExceptionDoesNotSurviveWithdrawalOrDeclineAndOtherSideCanInviteAfterCooldown(string command)
    {
        var clock = new Clock(); await using var f = new FoundationFactory(clock, memberBenefits: new TestBenefits()); await f.InitializeAsync(); var pair = await Seed(f, clock);
        using var a = Client(f, pair.A, pair.AccountA); using var b = Client(f, pair.B, pair.AccountB);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/block", new { expectedVersion = 1 })).StatusCode);
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/unblock", new { expectedVersion = 2 })).StatusCode);
        var outgoing = new { targetCompanyId = pair.B, tenantId = pair.Tenant, sourceType = "DIRECT" };
        var direct = await a.PostAsJsonAsync(Root(pair.A), outgoing);
        Assert.True(direct.StatusCode == HttpStatusCode.OK, await direct.Content.ReadAsStringAsync());
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        var responder = command == "withdraw" ? a : b; var company = command == "withdraw" ? pair.A : pair.B;
        Assert.Equal(HttpStatusCode.OK, (await responder.PostAsJsonAsync($"{Root(company)}/{pair.Connection}/{command}", new { expectedVersion = 4 })).StatusCode);
        var repeat = await a.PostAsJsonAsync(Root(pair.A), outgoing);
        Assert.Equal(HttpStatusCode.Conflict, repeat.StatusCode);
        Assert.Contains("CONNECTION_RETRY_COOLDOWN", await repeat.Content.ReadAsStringAsync());
        clock.UtcNow = clock.UtcNow.AddDays(2);
        Assert.Equal(HttpStatusCode.OK, (await b.PostAsJsonAsync(Root(pair.B), new { targetCompanyId = pair.A, tenantId = pair.Tenant, sourceType = "DIRECT" })).StatusCode);
    }

    [Fact]
    public async Task ImmediateInvitationAfterUnblockStillRequiresMembershipBenefits()
    {
        var clock = new Clock(); var benefits = new TestBenefits();
        await using var f = new FoundationFactory(clock, memberBenefits: benefits); await f.InitializeAsync(); var pair = await Seed(f, clock);
        using var a = Client(f, pair.A, pair.AccountA);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/block", new { expectedVersion = 1 })).StatusCode);
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/unblock", new { expectedVersion = 2 })).StatusCode);
        benefits.Allowed = false;
        var denied = await a.PostAsJsonAsync(Root(pair.A), new { targetCompanyId = pair.B, tenantId = pair.Tenant, sourceType = "DIRECT" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("MEMBERSHIP_BENEFIT_LIMIT_REACHED", await denied.Content.ReadAsStringAsync());
        await f.InspectAsync(async db => Assert.Equal(ConnectionStatus.CLOSED, (await db.Connections.SingleAsync()).Status));
    }

    [Fact]
    public async Task UnblockWithLegacyTimestampDifferenceStillAllowsItsActorAndHidesPrivateTime()
    {
        var clock = new Clock(); await using var f = new FoundationFactory(clock, memberBenefits: new TestBenefits());
        await f.InitializeAsync(); var pair = await Seed(f, clock);
        using var a = Client(f, pair.A, pair.AccountA); using var b = Client(f, pair.B, pair.AccountB);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/block", new { expectedVersion = 1 })).StatusCode);
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync($"{Root(pair.A)}/{pair.Connection}/unblock", new { expectedVersion = 2 })).StatusCode);
        await f.InspectAsync(async db => {
            var old = await db.ConnectionHistories.SingleAsync(h => h.FromStatus == ConnectionStatus.BLOCKED && h.ToStatus == ConnectionStatus.CLOSED);
            db.Entry(old).Property(h => h.OccurredAt).CurrentValue = old.OccurredAt.AddMilliseconds(8);
            await db.SaveChangesAsync();
        });
        var detail = (await b.GetFromJsonAsync<ConnectionDetailView>($"{Root(pair.B)}/{pair.Connection}"))!;
        Assert.Null(detail.Connection.ClosedAt);
        clock.UtcNow = clock.UtcNow.AddSeconds(1);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync(Root(pair.A), new { targetCompanyId = pair.B, tenantId = pair.Tenant, sourceType = "DIRECT" })).StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LegacyUnblockThenOtherSideClosePermitsOnlyUnblockerWithoutNewActivity(bool sentAfterOldUnblock)
    {
        var clock = new Clock(); await using var f = new FoundationFactory(clock, memberBenefits: new TestBenefits());
        await f.InitializeAsync(); var pair = await Seed(f, clock);
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        await f.InspectAsync(async db => {
            var connection = await db.Connections.SingleAsync();
            connection.Transition(pair.A, "BLOCKED", 1, clock.UtcNow);
            db.ConnectionHistories.Add(ConnectionHistory.Create(pair.Connection, ConnectionStatus.CONNECTED, ConnectionStatus.BLOCKED, pair.AccountA, null, clock.UtcNow));
            clock.UtcNow = clock.UtcNow.AddMinutes(1);
            // Model the retired BLOCKED -> CONNECTED behavior without reintroducing it in the domain.
            db.Entry(connection).Property(c => c.Status).CurrentValue = ConnectionStatus.CONNECTED;
            db.Entry(connection).Property(c => c.BlockedByCompanyId).CurrentValue = null;
            db.Entry(connection).Property(c => c.ClosedAt).CurrentValue = null;
            db.Entry(connection).Property(c => c.Version).CurrentValue = 3;
            db.ConnectionHistories.Add(ConnectionHistory.Create(pair.Connection, ConnectionStatus.BLOCKED, ConnectionStatus.CONNECTED, pair.AccountA, null, clock.UtcNow));
            var chat = await db.Conversations.SingleAsync();
            if (sentAfterOldUnblock) db.Messages.Add(Message.Send(chat.ConversationId, pair.AccountB, pair.B, "TEXT", "New activity", 0, 4000, clock.UtcNow));
            clock.UtcNow = clock.UtcNow.AddSeconds(27);
            connection.Transition(pair.B, "CLOSED", 3, clock.UtcNow); chat.Close();
            db.ConnectionHistories.Add(ConnectionHistory.Create(pair.Connection, ConnectionStatus.CONNECTED, ConnectionStatus.CLOSED, pair.AccountB, null, clock.UtcNow.AddMilliseconds(8)));
            await db.SaveChangesAsync();
        });
        clock.UtcNow = clock.UtcNow.AddSeconds(1);
        using var a = Client(f, pair.A, pair.AccountA); using var b = Client(f, pair.B, pair.AccountB);
        var other = await b.PostAsJsonAsync(Root(pair.B), new { targetCompanyId = pair.A, tenantId = pair.Tenant, sourceType = "DIRECT" });
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode); Assert.Contains("CONNECTION_RETRY_COOLDOWN", await other.Content.ReadAsStringAsync());
        var own = await a.PostAsJsonAsync(Root(pair.A), new { targetCompanyId = pair.B, tenantId = pair.Tenant, sourceType = "DIRECT" });
        Assert.Equal(sentAfterOldUnblock ? HttpStatusCode.Conflict : HttpStatusCode.OK, own.StatusCode);
        if (sentAfterOldUnblock) Assert.Contains("CONNECTION_RETRY_COOLDOWN", await own.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task NotificationDeliveryIsSilentForPrivateEventsAndLegacyUnblockButNormalUpdatesStillSend()
    {
        var clock = new Clock(); await using var f = new FoundationFactory(clock); await f.InitializeAsync(); var pair = await Seed(f, clock);
        var capture = new Capture(); using var http = new HttpClient(capture);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["NotificationInApp:BaseUrl"] = "https://notification.invalid/", ["NotificationInApp:KeyId"] = "test-only",
            ["NotificationInApp:Credential"] = new string('x', 64)
        }).Build();
        await f.InspectAsync(async db =>
        {
            var dispatcher = new B2BNotificationDispatcher(db, new Representatives(), new B2BNotificationSender(http, config, new EnvironmentStub()));
            foreach (var name in new[] { "Blocked", "Unblocked" })
            {
                Assert.Contains("BizConnect.B2BNetworking.Connection" + name + ".v1", B2BNotificationDispatcher.EventTypes);
                await dispatcher.DeliverAsync(Fact(pair, name, clock.UtcNow), default);
            }
            var connection = await db.Connections.SingleAsync(); connection.Transition(pair.A, "BLOCKED", 1, clock.UtcNow);
            await db.SaveChangesAsync();
            await dispatcher.DeliverAsync(Fact(pair, "Requested", clock.UtcNow), default);
            await dispatcher.DeliverAsync(Fact(pair, "Connected", clock.UtcNow), default);
            connection.Unblock(pair.A, 2, clock.UtcNow);
            db.ConnectionHistories.Add(ConnectionHistory.Create(pair.Connection, ConnectionStatus.BLOCKED, ConnectionStatus.CLOSED, pair.AccountA, null, clock.UtcNow));
            await db.SaveChangesAsync();
            await dispatcher.DeliverAsync(Fact(pair, "Closed", clock.UtcNow), default);
            Assert.Equal(0, capture.Calls);
            clock.UtcNow = clock.UtcNow.AddDays(2);
            connection.RequestAgain(pair.A, clock.UtcNow, TimeSpan.Zero);
            connection.Transition(pair.B, "CONNECTED", 4, clock.UtcNow);
            connection.Transition(pair.A, "CLOSED", 5, clock.UtcNow);
            db.ConnectionHistories.Add(ConnectionHistory.Create(pair.Connection, ConnectionStatus.CONNECTED, ConnectionStatus.CLOSED, pair.AccountA, null, clock.UtcNow));
            await db.SaveChangesAsync();
            await dispatcher.DeliverAsync(Fact(pair, "Closed", clock.UtcNow), default);
            Assert.Equal(1, capture.Calls);
        });
    }
    private static OutboxMessage Fact(Pair pair, string name, DateTimeOffset at) => new()
    {
        EventId = Guid.NewGuid(), EventType = "BizConnect.B2BNetworking.Connection" + name + ".v1", AggregateType = "Connection",
        AggregateId = pair.Connection, PayloadVersion = 1, Payload = JsonSerializer.Serialize(new ConnectionChangedV1(pair.Connection, "CLOSED", 3, pair.A)), OccurredAt = at
    };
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
