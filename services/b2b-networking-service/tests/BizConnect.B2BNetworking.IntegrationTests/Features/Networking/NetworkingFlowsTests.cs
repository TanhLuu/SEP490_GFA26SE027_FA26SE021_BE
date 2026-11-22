using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Infrastructure.Messaging;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests.Features.Networking;

[Collection(TestCollection.Name)]
public sealed class NetworkingFlowsTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture fixture;
    private readonly IntegrationWebApplicationFactory factory;
    private readonly HttpClient client;
    public NetworkingFlowsTests(PostgreSqlFixture fixture)
    {
        this.fixture = fixture; factory = new(fixture); client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.AccessToken());
    }
    public Task InitializeAsync() => fixture.ResetAsync();
    public async Task DisposeAsync() { client.Dispose(); await factory.DisposeAsync(); }
    private async Task WithDbAsync(Func<B2BNetworkingDbContext, Task> action)
    { using var scope = factory.Services.CreateScope(); await action(scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>()); }
    private async Task SeedCompanyAsync(Guid company, Guid tenant)
    {
        await WithDbAsync(async db => {
            db.Companies.Add(new CompanySearchProjection { CompanyId = company, DisplayName = "Integration company", Status = "ACTIVE", SourceVersion = 1, UpdatedAt = factory.Clock.UtcNow });
            db.Memberships.Add(new CompanyMembershipProjection { MembershipId = Guid.NewGuid(), CompanyId = company, TenantId = tenant, Status = "ACTIVE", SourceVersion = 1, UpdatedAt = factory.Clock.UtcNow });
            await db.SaveChangesAsync();
        });
    }
    private async Task<BusinessNeed> SeedNeedAsync(Guid company, Guid tenant, NeedType type, string title, DateTimeOffset? expiry = null)
    {
        var now = factory.Clock.UtcNow;
        var need = new BusinessNeed { BusinessNeedId = Guid.NewGuid(), CompanyId = company, CreatedByAccountId = factory.Iam.Account,
            Title = title, Description = title, NeedType = type, Status = BusinessNeedStatus.ACTIVE,
            CreatedAt = now.AddDays(-2), PublishedAt = now.AddDays(-1), UpdatedAt = now, ExpiresAt = expiry ?? now.AddDays(5), Version = 1 };
        need.Scopes.Add(new BusinessNeedScope { BusinessNeedId = need.BusinessNeedId, TenantId = tenant });
        await WithDbAsync(async db => { db.BusinessNeeds.Add(need); await db.SaveChangesAsync(); }); return need;
    }
    private static async Task ErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync(); Assert.True(response.StatusCode == status, body);
        using var json = JsonDocument.Parse(body); Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
    }
    private async Task<(Guid Tenant, Guid Target, Connection Connection)> DeclinedAsync()
    {
        var tenant = Guid.NewGuid(); var target = Guid.NewGuid();
        await SeedCompanyAsync(factory.Iam.Company, tenant); await SeedCompanyAsync(target, tenant);
        var connection = ConnectionRules.Request(factory.Iam.Company, target, factory.Clock.UtcNow.AddHours(-2));
        connection.Transition(target, ConnectionStatus.DECLINED, 0, factory.Clock.UtcNow.AddHours(-1));
        await WithDbAsync(async db => { db.Connections.Add(connection); await db.SaveChangesAsync(); }); return (tenant, target, connection);
    }
    [Fact]
    public async Task ConnectionRetryWithin24Hours_IsRejectedWithoutWrites()
    {
        var (tenant, target, connection) = await DeclinedAsync();
        using var response = await client.PostAsJsonAsync($"/api/companies/{factory.Iam.Company}/b2b/connections", new { targetCompanyId = target, tenantId = tenant, sourceType = "DIRECT" });
        await ErrorAsync(response, HttpStatusCode.Conflict, "CONNECTION_RETRY_COOLDOWN");
        await WithDbAsync(async db => {
            var stored = await db.Connections.SingleAsync(); Assert.Equal(ConnectionStatus.DECLINED, stored.Status); Assert.Equal(connection.Version, stored.Version);
            Assert.Empty(await db.ConnectionHistories.ToListAsync()); Assert.Empty(await db.Outbox.ToListAsync());
        });
        Assert.Equal(1, factory.External.Releases);
    }
    [Fact]
    public async Task ConnectionRetryAfter24Hours_PersistsHistoryAndOutbox()
    {
        var (tenant, target, connection) = await DeclinedAsync(); factory.Clock.Advance(TimeSpan.FromDays(1));
        using var response = await client.PostAsJsonAsync($"/api/companies/{factory.Iam.Company}/b2b/connections", new { targetCompanyId = target, tenantId = tenant, sourceType = "DIRECT" });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await WithDbAsync(async db => {
            var stored = await db.Connections.SingleAsync(); Assert.Equal(ConnectionStatus.PENDING, stored.Status); Assert.Equal(connection.Version + 1, stored.Version);
            Assert.Null(stored.ClosedAt); Assert.Single(await db.ConnectionHistories.ToListAsync());
            Assert.Contains(await db.Outbox.ToListAsync(), x => x.EventType.EndsWith("ConnectionRequested.v1"));
        });
    }
    [Fact]
    public async Task MessageOver10000Characters_IsRejectedWithoutMessageOrOutbox()
    {
        using var response = await client.PostAsJsonAsync($"/api/companies/{factory.Iam.Company}/b2b/conversations/{Guid.NewGuid()}/messages", new { messageType = "TEXT", content = new string('a', 10001) });
        await ErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_MESSAGE");
        await WithDbAsync(async db => { Assert.Empty(await db.Messages.ToListAsync()); Assert.Empty(await db.Outbox.ToListAsync()); });
    }
    [Fact]
    public async Task MoreThanFiveFiles_IsRejectedWithoutAttachmentOrOutbox()
    {
        using var form = new MultipartFormDataContent();
        for (var i = 0; i < 6; i++) form.Add(new ByteArrayContent([1, 2, 3]), "Files", $"file{i}.pdf");
        using var response = await client.PostAsync($"/api/companies/{factory.Iam.Company}/b2b/conversations/{Guid.NewGuid()}/messages/files", form);
        await ErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_MESSAGE_ATTACHMENTS");
        await WithDbAsync(async db => { Assert.Empty(await db.MessageAttachments.ToListAsync()); Assert.Empty(await db.Messages.ToListAsync()); Assert.Empty(await db.Outbox.ToListAsync()); });
    }
    [Fact]
    public async Task AiFailure_UsesKeywordRankingAndPersistsBasicRecommendations()
    {
        var tenant = Guid.NewGuid(); var matching = Guid.NewGuid(); var unrelated = Guid.NewGuid();
        await SeedCompanyAsync(factory.Iam.Company, tenant); await SeedCompanyAsync(matching, tenant); await SeedCompanyAsync(unrelated, tenant);
        var need = await SeedNeedAsync(factory.Iam.Company, tenant, NeedType.BUY, "stainless steel bolts");
        await SeedNeedAsync(matching, tenant, NeedType.SELL, "stainless steel bolts");
        await SeedNeedAsync(unrelated, tenant, NeedType.SELL, "organic coffee beans");
        using var response = await client.PostAsJsonAsync($"/api/companies/{factory.Iam.Company}/b2b/needs/{need.BusinessNeedId}/recommendations", new { tenantId = tenant, topK = 5 });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync()); Assert.Equal(1, factory.External.AiCalls);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var item = Assert.Single(json.RootElement.GetProperty("items").EnumerateArray()); Assert.Equal(matching, item.GetProperty("companyId").GetGuid());
        await WithDbAsync(async db => {
            var set = await db.NeedRecommendationSets.Include(x => x.Items).SingleAsync();
            Assert.StartsWith("basic1.", set.CandidateSetVersion); Assert.Equal(matching, Assert.Single(set.Items).CompanyId);
        });
    }
    [Fact]
    public async Task LifecycleMaintenance_ClosesExpiredPostsAndQueuesQuotaRelease()
    {
        var tenant = Guid.NewGuid(); var expired = await SeedNeedAsync(factory.Iam.Company, tenant, NeedType.BUY, "Expired", factory.Clock.UtcNow.AddSeconds(-1));
        var active = await SeedNeedAsync(factory.Iam.Company, tenant, NeedType.BUY, "Still active");
        using (var scope = factory.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<B2BLifecycleMaintenance>().RunAsync(CancellationToken.None);
        await WithDbAsync(async db => {
            Assert.Equal(BusinessNeedStatus.CLOSED, (await db.BusinessNeeds.SingleAsync(x => x.BusinessNeedId == expired.BusinessNeedId)).Status);
            Assert.Equal(BusinessNeedStatus.ACTIVE, (await db.BusinessNeeds.SingleAsync(x => x.BusinessNeedId == active.BusinessNeedId)).Status);
            var release = Assert.Single(await db.Outbox.ToListAsync()); Assert.Contains(expired.BusinessNeedId.ToString("N"), release.Payload);
        });
    }
    [Fact]
    public async Task RlsScopeSwitch_OnlyReadsCurrentTenantWithoutSqlFilter()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); await SeedNeedAsync(factory.Iam.Company, a, NeedType.BUY, "A"); await SeedNeedAsync(factory.Iam.Company, b, NeedType.BUY, "B");
        await using var connection = new NpgsqlConnection(fixture.ConnectionString); await connection.OpenAsync();
        await using (var role = new NpgsqlCommand("SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname=current_user", connection)) Assert.False((bool)(await role.ExecuteScalarAsync())!);
        await using (var flags = new NpgsqlCommand("SELECT relrowsecurity AND relforcerowsecurity FROM pg_class WHERE oid='public.\"BusinessNeedScope\"'::regclass", connection)) Assert.True((bool)(await flags.ExecuteScalarAsync())!);
        foreach (var tenant in new[] { a, b })
        {
            await using var scope = new NpgsqlCommand("SELECT set_config('app.tenant_scope','tenant',false),set_config('app.tenant_id',@tenant,false)", connection); scope.Parameters.AddWithValue("tenant", tenant.ToString()); await scope.ExecuteNonQueryAsync();
            await using var query = new NpgsqlCommand("SELECT \"TenantId\" FROM \"BusinessNeedScope\"", connection); await using var rows = await query.ExecuteReaderAsync();
            Assert.True(await rows.ReadAsync()); Assert.Equal(tenant, rows.GetGuid(0)); Assert.False(await rows.ReadAsync());
        }
    }
    [Fact]
    public async Task RlsScope_RejectsMovingScopeToAnotherTenant()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var need = await SeedNeedAsync(factory.Iam.Company, a, NeedType.BUY, "A");
        await using var connection = new NpgsqlConnection(fixture.ConnectionString); await connection.OpenAsync();
        await using var scope = new NpgsqlCommand("SELECT set_config('app.tenant_scope','tenant',false),set_config('app.tenant_id',@tenant,false)", connection); scope.Parameters.AddWithValue("tenant", a.ToString()); await scope.ExecuteNonQueryAsync();
        await using var command = new NpgsqlCommand("UPDATE \"BusinessNeedScope\" SET \"TenantId\"=@tenant WHERE \"BusinessNeedId\"=@need", connection); command.Parameters.AddWithValue("tenant", b); command.Parameters.AddWithValue("need", need.BusinessNeedId);
        var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync()); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
        await WithDbAsync(async db => Assert.Equal(a, (await db.BusinessNeedScopes.SingleAsync()).TenantId));
    }
}
