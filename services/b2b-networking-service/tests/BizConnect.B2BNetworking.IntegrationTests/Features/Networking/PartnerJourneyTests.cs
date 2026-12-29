using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests.Features.Networking;

[Collection(TestCollection.Name), Trait("Flow", "MF03")]
public sealed class PartnerJourneyTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture fixture;
    private readonly IntegrationWebApplicationFactory factory;
    private readonly HttpClient client;
    private readonly Guid tenant = Guid.NewGuid();
    private readonly Guid partner = Guid.NewGuid();
    private Guid Company => factory.Iam.Company;
    private string Root => $"/api/companies/{Company}/b2b";

    public PartnerJourneyTests(PostgreSqlFixture fixture)
    {
        this.fixture = fixture;
        factory = new(fixture);
        client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.AccessToken());
    }

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        await WithDbAsync(async db =>
        {
            foreach (var company in new[] { Company, partner })
            {
                db.Companies.Add(new() { CompanyId = company, DisplayName = "Integration company", Status = "ACTIVE", SourceVersion = 1, UpdatedAt = factory.Clock.UtcNow });
                db.Memberships.Add(new() { MembershipId = Guid.NewGuid(), CompanyId = company, TenantId = tenant, Status = "ACTIVE", SourceVersion = 1, UpdatedAt = factory.Clock.UtcNow });
            }
            await db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task Post_IsAPrivateDraftUntilItIsPublished_AndLeavesTheListWhenClosed()
    {
        var group = ProductCategoryRules.Create("FOOD", "Nông sản", null, 1, true, factory.Clock.UtcNow);
        var category = ProductCategoryRules.Create("RICE", "Gạo", group.ProductCategoryId, null, true, factory.Clock.UtcNow);
        await WithDbAsync(async db => { db.ProductCategories.AddRange(group, category); await db.SaveChangesAsync(); });
        var draft = await PostAsync(Root + "/needs", new
        {
            title = "Cần mua gạo ST25", description = "Mua gạo ST25 đóng bao 25 kg, giao tại kho.", needType = "BUY",
            associationScopeTenantIds = new[] { tenant }, productCategoryId = category.ProductCategoryId
        });
        var id = draft.GetProperty("businessNeedId").GetGuid();
        Assert.Equal("DRAFT", draft.GetProperty("status").GetString());
        Assert.Empty(await PublishedAsync());

        var published = await PostAsync($"{Root}/needs/{id}/activate", new { expectedVersion = Version(draft) });
        Assert.Equal(id, Assert.Single(await PublishedAsync()).GetProperty("businessNeedId").GetGuid());

        await PostAsync($"{Root}/needs/{id}/close", new { expectedVersion = Version(published) });
        Assert.Empty(await PublishedAsync());
    }

    [Fact]
    public async Task ConnectedCompanies_ExchangeMessagesInOneConversation()
    {
        var connection = await SeedConnectionAsync(ConnectionStatus.CONNECTED);
        var conversation = (await PostAsync($"{Root}/connections/{connection.ConnectionId}/conversation", new { })).GetProperty("conversationId").GetGuid();
        var again = (await PostAsync($"{Root}/connections/{connection.ConnectionId}/conversation", new { })).GetProperty("conversationId").GetGuid();
        Assert.Equal(conversation, again);

        await PostAsync($"{Root}/conversations/{conversation}/messages", new { messageType = "TEXT", content = "Chào bạn, mình trao đổi thêm nhé." });

        var page = await client.GetFromJsonAsync<JsonElement>($"{Root}/conversations/{conversation}/messages");
        Assert.Equal("Chào bạn, mình trao đổi thêm nhé.", Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("content").GetString());
        await WithDbAsync(async db => Assert.Single(await db.Outbox.Where(x => x.EventType.Contains("Message")).ToListAsync()));
    }

    [Fact]
    public async Task CompaniesNotConnectedYet_CannotOpenAConversation()
    {
        var connection = await SeedConnectionAsync(null);
        using var response = await client.PostAsJsonAsync($"{Root}/connections/{connection.ConnectionId}/conversation", new { });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await WithDbAsync(async db => Assert.Empty(await db.Conversations.ToListAsync()));
    }

    [Fact]
    public async Task ReceivedRequest_IsAcceptedOnce()
    {
        var connection = await SeedConnectionAsync(null, fromPartner: true);
        var accept = $"{Root}/connections/{connection.ConnectionId}/accept";
        await PostAsync(accept, new { expectedVersion = connection.Version });
        using var stale = await client.PostAsJsonAsync(accept, new { expectedVersion = connection.Version });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        await WithDbAsync(async db => Assert.Equal(ConnectionStatus.CONNECTED, (await db.Connections.SingleAsync()).Status));
    }

    [Fact]
    public async Task Meeting_IsMarkedAsHeldOnlyAfterItTookPlace()
    {
        var connection = await SeedConnectionAsync(ConnectionStatus.CONNECTED);
        var now = factory.Clock.UtcNow;
        var start = now.AddHours(1);
        var host = Guid.NewGuid();
        var meeting = MeetingRules.Create(connection.ConnectionId, host, "Trao đổi hợp đồng", null, "ONLINE", null, "https://meet.com/xyz", start, start.AddHours(1), now);
        await WithDbAsync(async db =>
        {
            db.Meetings.Add(meeting);
            db.MeetingParticipants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, partner, host, now));
            db.MeetingParticipants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, Company, factory.Iam.Account));
            await db.SaveChangesAsync();
        });
        var accepted = Version(await PostAsync($"{Root}/meetings/{meeting.MeetingId}/accept", new { expectedVersion = meeting.Version }));
        var complete = $"{Root}/meetings/{meeting.MeetingId}/complete";
        using (var early = await client.PostAsJsonAsync(complete, new { expectedVersion = accepted }))
            Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);

        factory.Clock.Advance(TimeSpan.FromHours(3));
        var held = await PostAsync(complete, new { expectedVersion = accepted });
        Assert.Equal("COMPLETED", held.GetProperty("status").GetString());
    }

    private async Task<Connection> SeedConnectionAsync(ConnectionStatus? status, bool fromPartner = false)
    {
        var now = factory.Clock.UtcNow;
        var connection = fromPartner ? ConnectionRules.Request(partner, Company, now.AddHours(-2)) : ConnectionRules.Request(Company, partner, now.AddHours(-2));
        if (status is { } target) connection.Transition(partner, target, 0, now.AddHours(-1));
        await WithDbAsync(async db =>
        {
            db.Connections.Add(connection);
            db.ConnectionContexts.Add(new() { ConnectionContextId = Guid.NewGuid(), ConnectionId = connection.ConnectionId, TenantId = tenant, SourceType = ConnectionSourceType.DIRECT, CreatedAt = now });
            await db.SaveChangesAsync();
        });
        return connection;
    }

    private async Task<JsonElement[]> PublishedAsync() =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/tenants/{tenant}/b2b/needs")).GetProperty("items").EnumerateArray().ToArray();

    private async Task<JsonElement> PostAsync(string path, object body)
    {
        using var response = await client.PostAsJsonAsync(path, body);
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {path}: {content}");
        return JsonSerializer.Deserialize<JsonElement>(content);
    }

    private static long Version(JsonElement view) => view.GetProperty("version").GetInt64();

    private async Task WithDbAsync(Func<B2BNetworkingDbContext, Task> action)
    {
        using var scope = factory.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>());
    }
}
