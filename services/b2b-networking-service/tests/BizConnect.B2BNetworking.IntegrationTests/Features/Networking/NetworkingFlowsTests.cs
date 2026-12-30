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
[Trait("Flow", "MF03")]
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
    [Fact]
    public Task CategoryAvailabilityUsesAllChildrenBeforeFilteringAndPaging() =>
        WithDbAsync(async db =>
        {
            var now = factory.Clock.UtcNow;
            var root = ProductCategoryRules.Create("FOOD", "Food", null, 1, true, now);
            var child = ProductCategoryRules.Create("RICE", "Rice", root.ProductCategoryId, null, false, now);
            db.ProductCategories.AddRange(root, child);
            await db.SaveChangesAsync();
            var store = new Infrastructure.Persistence.Stores.ProductCategoryStore(db);

            var empty = await store.ListAsync("Food", false, null, true, 1, 1, default);
            Assert.False(Assert.Single(empty.Items).IsAvailable);
            child.Update("RICE", "Rice", root.ProductCategoryId, null, true, child.Version, now);
            await db.SaveChangesAsync();
            var enabled = await store.ListAsync(null, true, null, false, 1, 1, default);
            Assert.Equal(2, enabled.TotalCount);
            Assert.True(Assert.Single(enabled.Items).IsAvailable);
            root.Update("FOOD", "Food", null, 1, false, root.Version, now);
            await db.SaveChangesAsync();
            var locked = Assert.Single((await store.ListAsync(null, false, root.ProductCategoryId, false, 1, 1, default)).Items);
            Assert.True(locked.IsActive);
            Assert.False(locked.ParentActive);
            Assert.False(locked.IsAvailable);
        });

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
    [Theory]
    [InlineData("ACTIVE_COMPANY_REQUIRED")]
    [InlineData("MEMBERSHIP_NOT_ACTIVE")]
    [InlineData("TENANT_NOT_ACTIVE")]
    public async Task OneRefusedCompanyDoesNotStopCountingTheOpenPostsOfTheOthers(string refusal)
    {
        var tenant = Guid.NewGuid();
        // The worker reads companies in id order, so the refused one comes first.
        var refused = Guid.Parse("00000000-0000-4000-8000-000000000001");
        var other = Guid.Parse("ffffffff-ffff-4fff-bfff-ffffffffffff");
        await SeedCompanyAsync(refused, tenant);
        await SeedCompanyAsync(other, tenant);
        await SeedNeedAsync(refused, tenant, NeedType.SELL, "Refused");
        var counted = await SeedNeedAsync(other, tenant, NeedType.SELL, "Counted");
        factory.External.RefusedCompanies[refused] = refusal;

        using var worker = ActivatorUtilities.CreateInstance<MemberBenefitBaselineWorker>(factory.Services);
        await worker.StartAsync(default);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!factory.External.Registered.ContainsKey(other) && DateTime.UtcNow < deadline) await Task.Delay(50);
        await worker.StopAsync(default);

        Assert.False(factory.External.Registered.ContainsKey(refused));
        Assert.Equal([counted.BusinessNeedId.ToString("N")], factory.External.Registered[other]);
    }
    [Fact]
    public async Task UnblockingRequiresBothCompaniesToWait()
    {
        var tenant = Guid.NewGuid();
        var own = factory.Iam.Company;
        var partner = Guid.NewGuid();
        await SeedCompanyAsync(own, tenant);
        await SeedCompanyAsync(partner, tenant);
        var c = ConnectionRules.Request(own, partner, factory.Clock.UtcNow);
        c.Transition(own, ConnectionStatus.BLOCKED, 0, factory.Clock.UtcNow);
        await WithDbAsync(async db => { db.Connections.Add(c); await db.SaveChangesAsync(); });
        var path = $"/api/companies/{own}/b2b/connections";
        using var unblock = await client.PostAsJsonAsync($"{path}/{c.ConnectionId}/unblock", new { expectedVersion = c.Version });
        unblock.EnsureSuccessStatusCode();
        var detail = (await client.GetFromJsonAsync<JsonElement>($"{path}/{c.ConnectionId}")).GetProperty("connection");
        Assert.Equal(factory.Clock.UtcNow.AddMinutes(15), detail.GetProperty("retryAt").GetDateTimeOffset(), TimeSpan.FromMilliseconds(1));
        await WithDbAsync(async db => {
            var row = await db.Connections.SingleAsync();
            Assert.Equal(row.RetryAt(own, TimeSpan.FromMinutes(15)), row.RetryAt(partner, TimeSpan.FromMinutes(15)));
        });
        using var early = await client.PostAsJsonAsync(path, new { targetCompanyId = partner, tenantId = tenant, sourceType = "DIRECT" });
        await ErrorAsync(early, HttpStatusCode.Conflict, "CONNECTION_RETRY_COOLDOWN");
        factory.Clock.Advance(TimeSpan.FromMinutes(15));
        using var ready = await client.PostAsJsonAsync(path, new { targetCompanyId = partner, tenantId = tenant, sourceType = "DIRECT" });
        ready.EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AcceptanceChecksTheInvitingAssociation(bool left)
    {
        var own = factory.Iam.Company;
        var partner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        await SeedCompanyAsync(own, other);
        await SeedCompanyAsync(partner, other);
        var c = ConnectionRules.Request(partner, own, factory.Clock.UtcNow);
        await WithDbAsync(async db => {
            db.Connections.Add(c);
            db.ConnectionContexts.Add(ConnectionContextRules.Create(c.ConnectionId, other, "DIRECT", null, c.RequestedAt.AddDays(-1)));
            db.ConnectionContexts.Add(ConnectionContextRules.Create(c.ConnectionId, tenant, "DIRECT", null, c.RequestedAt));
            foreach (var company in new[] { own, partner })
                db.Memberships.Add(new CompanyMembershipProjection { MembershipId = Guid.NewGuid(), CompanyId = company,
                    TenantId = tenant, Status = left && company == partner ? "CANCELLED" : "ACTIVE", SourceVersion = 1, UpdatedAt = factory.Clock.UtcNow });
            await db.SaveChangesAsync();
        });
        using var response = await client.PostAsJsonAsync($"/api/companies/{own}/b2b/connections/{c.ConnectionId}/accept", new { expectedVersion = c.Version });
        if (left) await ErrorAsync(response, HttpStatusCode.Forbidden, "SAME_TENANT_MEMBERSHIP_REQUIRED");
        else response.EnsureSuccessStatusCode();
        await WithDbAsync(async db => Assert.Equal(left ? ConnectionStatus.PENDING : ConnectionStatus.CONNECTED, (await db.Connections.SingleAsync()).Status));
    }

    private async Task<(Guid Tenant, Guid Target, Connection Connection)> DeclinedAsync()
    {
        var tenant = Guid.NewGuid(); var target = Guid.NewGuid();
        await SeedCompanyAsync(factory.Iam.Company, tenant); await SeedCompanyAsync(target, tenant);
        var connection = ConnectionRules.Request(factory.Iam.Company, target, factory.Clock.UtcNow.AddHours(-2));
        connection.Transition(target, ConnectionStatus.DECLINED, 0, factory.Clock.UtcNow);
        await WithDbAsync(async db => { db.Connections.Add(connection); await db.SaveChangesAsync(); }); return (tenant, target, connection);
    }
    [Fact]
    public async Task WithdrawnInvitationExpiresForSenderOnlyAndIsNotDelivered()
    {
        var tenant = Guid.NewGuid();
        var target = Guid.NewGuid();
        var own = factory.Iam.Company;
        await SeedCompanyAsync(own, tenant);
        await SeedCompanyAsync(target, tenant);
        var path = $"/api/companies/{own}/b2b/connections";
        using var created = await client.PostAsJsonAsync(path, new { targetCompanyId = target, tenantId = tenant, sourceType = "DIRECT" });
        created.EnsureSuccessStatusCode();
        var pending = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = pending.GetProperty("connectionId").GetGuid();
        using var withdrawn = await client.PostAsJsonAsync($"{path}/{id}/withdraw", new { expectedVersion = pending.GetProperty("version").GetInt64() });
        withdrawn.EnsureSuccessStatusCode();
        var view = (await client.GetFromJsonAsync<JsonElement>($"{path}/{id}")).GetProperty("connection");
        Assert.Equal(factory.Clock.UtcNow.AddMinutes(15), view.GetProperty("retryAt").GetDateTimeOffset(), TimeSpan.FromMilliseconds(1));
        Assert.Equal(tenant, Assert.Single(view.GetProperty("sharedTenantIds").EnumerateArray()).GetGuid());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
        var invitation = await db.Outbox.SingleAsync(x => x.EventType.EndsWith("ConnectionRequested.v1"));
        var dispatcher = scope.ServiceProvider.GetRequiredService<B2BNotificationDispatcher>();
        await dispatcher.DeliverAsync(invitation, default);
        var row = await db.Connections.SingleAsync();
        Assert.Null(row.RetryAt(target, TimeSpan.FromMinutes(15)));
        row.RequestAgain(target, factory.Clock.UtcNow, TimeSpan.FromMinutes(15));
        await db.SaveChangesAsync();
        await dispatcher.DeliverAsync(invitation, default);
    }

    [Fact]
    public async Task ConcurrentRequestsUseOneConnectionAndOneAllowance()
    {
        var (tenant, target, _) = await DeclinedAsync();
        factory.Clock.Advance(TimeSpan.FromMinutes(15));
        Task<HttpResponseMessage> Send() => client.PostAsJsonAsync($"/api/companies/{factory.Iam.Company}/b2b/connections",
            new { targetCompanyId = target, tenantId = tenant, sourceType = "DIRECT" });
        var results = await Task.WhenAll(Send(), Send());
        Assert.Single(results, r => r.IsSuccessStatusCode);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        foreach (var result in results) result.Dispose();
        Assert.Equal(1, factory.External.Consumed - factory.External.Releases);
        await WithDbAsync(async db =>
        {
            Assert.Single(await db.Connections.ToListAsync());
            Assert.Single(await db.ConnectionHistories.ToListAsync());
            Assert.Single(await db.Outbox.ToListAsync());
        });
    }

    [Fact]
    public async Task ConnectionRetryWithin15Minutes_IsRejectedWithoutWrites()
    {
        var (tenant, target, connection) = await DeclinedAsync(); factory.Clock.Advance(TimeSpan.FromSeconds(899));
        using var response = await client.PostAsJsonAsync($"/api/companies/{factory.Iam.Company}/b2b/connections", new { targetCompanyId = target, tenantId = tenant, sourceType = "DIRECT" });
        await ErrorAsync(response, HttpStatusCode.Conflict, "CONNECTION_RETRY_COOLDOWN");
        await WithDbAsync(async db => {
            var stored = await db.Connections.SingleAsync(); Assert.Equal(ConnectionStatus.DECLINED, stored.Status); Assert.Equal(connection.Version, stored.Version);
            Assert.Empty(await db.ConnectionHistories.ToListAsync()); Assert.Empty(await db.Outbox.ToListAsync());
        });
        Assert.Equal(1, factory.External.Releases);
    }
    [Fact]
    public async Task ConnectionRetryAfter15Minutes_PersistsHistoryAndOutbox()
    {
        var (tenant, target, connection) = await DeclinedAsync(); factory.Clock.Advance(TimeSpan.FromMinutes(15));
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
        // A second, misspelled post must not duplicate the recommended partner.
        await SeedNeedAsync(matching, tenant, NeedType.SELL, "stainless steel blots");
        await SeedNeedAsync(unrelated, tenant, NeedType.SELL, "organic coffee beans");
        await SeedNeedAsync(unrelated, tenant, NeedType.SELL, "Spare parts for stainless steel bolts");
        using var response = await client.PostAsJsonAsync($"/api/companies/{factory.Iam.Company}/b2b/needs/{need.BusinessNeedId}/recommendations", new { tenantId = tenant, topK = 5 });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync()); Assert.Equal(1, factory.External.AiCalls);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var item = Assert.Single(json.RootElement.GetProperty("items").EnumerateArray()); Assert.Equal(matching, item.GetProperty("companyId").GetGuid());
        await WithDbAsync(async db => {
            var set = await db.NeedRecommendationSets.Include(x => x.Items).SingleAsync();
            Assert.StartsWith("basic2.", set.CandidateSetVersion); Assert.Equal(matching, Assert.Single(set.Items).CompanyId);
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

    [Fact]
    public async Task RejoinSnapshot_RemovesOldScopeButPreservesNewPublication()
    {
        var tenant = Guid.NewGuid();
        var company = factory.Iam.Company;
        await SeedCompanyAsync(company, tenant);
        var old = await SeedNeedAsync(company, tenant, NeedType.SELL, "Before leaving");
        var current = await SeedNeedAsync(company, tenant, NeedType.SELL, "After rejoining");
        var cutoff = factory.Clock.UtcNow.AddDays(-1);
        await WithDbAsync(async db =>
        {
            (await db.BusinessNeedScopes.SingleAsync(s => s.BusinessNeedId == current.BusinessNeedId)).AddedAt = factory.Clock.UtcNow;
            await db.SaveChangesAsync();
        });
        await WithDbAsync(async db =>
        {
            var snapshot = await db.Memberships.AsNoTracking().SingleAsync();
            snapshot.SourceVersion += 2;
            var store = new Infrastructure.Persistence.Stores.ProjectionStore(db, factory.Clock);
            await store.UpsertAsync(snapshot, default, cutoff);
            await db.SaveChangesAsync();
        });
        await WithDbAsync(async db =>
        {
            Assert.Equal(current.BusinessNeedId, (await db.BusinessNeedScopes.SingleAsync()).BusinessNeedId);
            Assert.Equal(BusinessNeedStatus.PAUSED, (await db.BusinessNeeds.SingleAsync(x => x.BusinessNeedId == old.BusinessNeedId)).Status);
        });
    }

    [Fact]
    public async Task Departures_RemoveOnlyDepartedScopesAndPauseLast_WithoutRestoringOnRejoin()
    {
        var tenant = Guid.NewGuid();
        var other = Guid.NewGuid();
        var company = factory.Iam.Company;
        await SeedCompanyAsync(company, tenant);
        var post = await SeedNeedAsync(company, tenant, NeedType.SELL, "Coffee");
        await WithDbAsync(async db =>
        {
            db.BusinessNeedScopes.Add(new BusinessNeedScope { BusinessNeedId = post.BusinessNeedId, TenantId = other, AddedAt = factory.Clock.UtcNow });
            db.Memberships.Add(new CompanyMembershipProjection { CompanyId = company, MembershipId = Guid.NewGuid(),
                TenantId = other, Status = "ACTIVE", SourceVersion = 1, UpdatedAt = factory.Clock.UtcNow });
            await db.SaveChangesAsync();
        });
        async Task Change(Guid id, string status, long version, int scopes, int releases)
        {
            await WithDbAsync(async db =>
            {
                var stored = await db.Memberships.AsNoTracking().SingleAsync(x => x.TenantId == id);
                stored.Status = status;
                stored.SourceVersion = version;
                var store = new Infrastructure.Persistence.Stores.ProjectionStore(db, factory.Clock);
                await store.UpsertAsync(stored, default);
                await db.SaveChangesAsync();
            });
            await WithDbAsync(async db =>
            {
                var saved = await db.BusinessNeeds.Include(p => p.Scopes).SingleAsync();
                Assert.Equal(scopes, saved.Scopes.Count);
                Assert.Equal(scopes == 0 ? BusinessNeedStatus.PAUSED : BusinessNeedStatus.ACTIVE, saved.Status);
                Assert.Equal(releases, await db.Outbox.CountAsync(x => x.EventType == MemberBenefitReleaseQueue.EventType));
            });
        }
        await Change(tenant, "SUSPENDED", 2, 2, 0);
        await Change(tenant, "CANCELLED", 3, 1, 1);
        await Change(tenant, "CANCELLED", 3, 1, 1);
        await Change(other, "CANCELLED", 2, 0, 2);
        await Change(tenant, "ACTIVE", 4, 0, 2);
    }

    [Fact]
    public async Task BlockedCompany_IsAbsentFromDirectoryAndPostsBeforePagination()
    {
        var tenant = Guid.NewGuid();
        var target = Guid.NewGuid();
        var company = factory.Iam.Company;
        await SeedCompanyAsync(company, tenant);
        await SeedCompanyAsync(target, tenant);
        var need = await SeedNeedAsync(target, tenant, NeedType.SELL, "Coffee");
        var now = factory.Clock.UtcNow;
        var pair = ConnectionRules.Request(target, company, now.AddHours(-1));
        await WithDbAsync(async db => { db.Connections.Add(pair); await db.SaveChangesAsync(); });
        var root = $"/api/tenants/{tenant}/b2b";
        var url = $"{root}/needs/{need.BusinessNeedId}";
        var summary = (await client.GetFromJsonAsync<JsonElement>(url)).GetProperty("connection");
        Assert.True(summary.GetProperty("isIncoming").GetBoolean());
        Assert.Equal("PENDING", summary.GetProperty("status").GetString());
        using var block = await client.PostAsJsonAsync($"/api/companies/{company}/b2b/connections/{pair.ConnectionId}/block",
            new { expectedVersion = pair.Version });
        Assert.True(block.IsSuccessStatusCode, await block.Content.ReadAsStringAsync());
        foreach (var list in new[] { "needs", "companies" })
            Assert.Equal(0, (await client.GetFromJsonAsync<JsonElement>($"{root}/{list}")).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task ReciprocalMatch_IgnoresPersonalDismissalButRequiresCurrentEvidence()
    {
        var tenant = Guid.NewGuid();
        var target = Guid.NewGuid();
        var company = factory.Iam.Company;
        await SeedCompanyAsync(company, tenant);
        await SeedCompanyAsync(target, tenant);
        var post = await SeedNeedAsync(target, tenant, NeedType.SELL, "Coffee seller");
        var evidence = await SeedNeedAsync(company, tenant, NeedType.BUY, "Coffee buyer");
        await WithDbAsync(async db =>
        {
            var now = factory.Clock.UtcNow;
            var set = NeedRecommendationSetRules.Create(post.BusinessNeedId, tenant, now);
            set.Complete(post.Version, "product1.test", null, [new(company, 0.8, 1,
                MatchedPostId: evidence.BusinessNeedId, MatchedPostVersion: evidence.Version)], now);
            db.NeedRecommendationSets.Add(set);
            var feedback = NeedRecommendationFeedbackRules.Create(post.BusinessNeedId, company, now);
            feedback.Dismiss(now);
            db.NeedRecommendationFeedback.Add(feedback);
            await db.SaveChangesAsync();
        });
        var url = $"/api/companies/{company}/b2b/recommended-posts?tenantId={tenant}";
        async Task<int> Count() => (await client.GetFromJsonAsync<JsonElement>(url)).GetProperty("totalCount").GetInt32();
        Assert.Equal(1, await Count());
        await WithDbAsync(async db =>
        {
            var row = await db.BusinessNeeds.SingleAsync(p => p.BusinessNeedId == evidence.BusinessNeedId);
            row.Version++;
            row.Title = "Other product";
            await db.SaveChangesAsync();
        });
        Assert.Equal(0, await Count());
    }

    [Fact]
    public async Task ConcurrentMeetingRetriesAndConnectionClose_PersistOnce()
    {
        var tenant = Guid.NewGuid();
        var target = Guid.NewGuid();
        var company = factory.Iam.Company;
        var now = factory.Clock.UtcNow;
        await SeedCompanyAsync(company, tenant);
        await SeedCompanyAsync(target, tenant);
        var connection = ConnectionRules.Request(company, target, now.AddHours(-2));
        connection.Transition(target, ConnectionStatus.CONNECTED, 0, now.AddHours(-1));
        await WithDbAsync(async db =>
        {
            db.Connections.Add(connection);
            db.ConnectionContexts.Add(new ConnectionContext { ConnectionContextId = Guid.NewGuid(),
                ConnectionId = connection.ConnectionId, TenantId = tenant, SourceType = ConnectionSourceType.DIRECT, CreatedAt = now });
            await db.SaveChangesAsync();
        });
        var root = $"/api/companies/{company}/b2b";
        var path = $"{root}/connections/{connection.ConnectionId}";
        var body = new { clientRequestId = Guid.NewGuid(), tenantId = tenant, title = "Test meeting",
            meetingType = "ONLINE", meetingUrl = "https://meet.com/xyz", startsAt = now.AddHours(1), endsAt = now.AddHours(2) };
        var responses = await Task.WhenAll(client.PostAsJsonAsync(path + "/meetings", body), client.PostAsJsonAsync(path + "/meetings", body));
        foreach (var response in responses)
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(1, factory.External.Consumed - factory.External.Releases);
        var page = await client.GetFromJsonAsync<JsonElement>(root + "/meetings?view=upcoming");
        Assert.Equal("Integration company", Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("partnerName").GetString());
        var detail = await client.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal(1, detail.GetProperty("connection").GetProperty("upcomingMeetingCount").GetInt32());
        using var closed = await client.PostAsJsonAsync(path + "/close", new { expectedVersion = connection.Version });
        Assert.True(closed.IsSuccessStatusCode, await closed.Content.ReadAsStringAsync());
        var after = await client.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal(0, after.GetProperty("connection").GetProperty("upcomingMeetingCount").GetInt32());
        Assert.True(after.GetProperty("connection").GetProperty("retryAt").GetDateTimeOffset() > now);
        await WithDbAsync(async db =>
        {
            Assert.Equal(MeetingStatus.CANCELLED, (await db.Meetings.SingleAsync()).Status);
            Assert.Equal(2, await db.MeetingHistories.CountAsync());
            Assert.Single(await db.Outbox.Where(x => x.EventType.EndsWith("MeetingCancelled.v1")).ToListAsync());
        });
    }

    [Fact]
    public async Task PendingInvite_RejectsStaleAcceptance_AndChecksOverlapAfterConfirmation()
    {
        var tenant = Guid.NewGuid();
        var target = Guid.NewGuid();
        var company = factory.Iam.Company;
        var now = factory.Clock.UtcNow;
        await SeedCompanyAsync(company, tenant);
        await SeedCompanyAsync(target, tenant);
        var connection = ConnectionRules.Request(company, target, now.AddHours(-2));
        connection.Transition(target, ConnectionStatus.CONNECTED, 0, now.AddHours(-1));
        var start = now.AddDays(1);
        var meeting = MeetingRules.Create(connection.ConnectionId, Guid.NewGuid(), "Meeting", null, "ONLINE",
            null, "https://meet.com/xyz", start, start.AddHours(1), now);
        await WithDbAsync(async db =>
        {
            db.Connections.Add(connection);
            db.Meetings.Add(meeting);
            db.MeetingParticipants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, target, meeting.CreatedByAccountId, now));
            db.MeetingParticipants.Add(MeetingParticipantRules.Invite(meeting.MeetingId, company, factory.Iam.Account));
            await db.SaveChangesAsync();
        });
        var path = $"/api/companies/{company}/b2b/meetings";
        async Task<int> Count(string filter)
        {
            var page = await client.GetFromJsonAsync<JsonElement>(path + "?view=" + filter);
            return page.GetProperty("totalCount").GetInt32();
        }
        Assert.Equal(1, await Count("pending"));
        var accept = $"{path}/{meeting.MeetingId}/accept";
        using var stale = await client.PostAsJsonAsync(accept, new { expectedVersion = meeting.Version + 1 });
        await ErrorAsync(stale, HttpStatusCode.Conflict, "MEETING_VERSION_CONFLICT");
        using var ok = await client.PostAsJsonAsync(accept, new { expectedVersion = meeting.Version });
        Assert.True(ok.IsSuccessStatusCode, await ok.Content.ReadAsStringAsync());
        Assert.Equal(0, await Count("pending"));
        var to = start.UtcDateTime.AddHours(2);
        Assert.Equal(1, await Count($"overlap&from={start.UtcDateTime.AddMinutes(30):O}&to={to:O}"));
        Assert.Equal(0, await Count($"overlap&from={start.UtcDateTime.AddHours(1):O}&to={to:O}"));
    }
}
