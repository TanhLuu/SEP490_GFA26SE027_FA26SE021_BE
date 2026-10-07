using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.B2BNetworking.API.Controllers;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class BusinessNeedTests
{
    [Fact]
    public async Task Create_PersistsTrustedDraftAndMultipleDeduplicatedScopesWithPendingOutbox()
    {
        await using var factory = new FoundationFactory(new TestClock());
        await factory.InitializeAsync();
        var company = Guid.NewGuid(); var first = Guid.NewGuid(); var second = Guid.NewGuid();
        await SeedAsync(factory, company, first, second);
        using var client = Client(factory, company);
        var response = await client.PostAsJsonAsync(OwnerRoute(company), new
        {
            Title = "  Partner search  ",
            Description = "Business need description",
            NeedType = "FIND_PARTNER",
            Visibility = "ASSOCIATION_SCOPED",
            AssociationScopeTenantIds = new[] { first, first, second },
            CreatedByAccountId = Guid.Empty,
            Status = "ACTIVE",
            Version = 99
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var need = (await response.Content.ReadFromJsonAsync<BusinessNeedView>())!;
        var account = new JwtSecurityTokenHandler().ReadJwtToken(client.DefaultRequestHeaders.Authorization!.Parameter).Claims.Single(x => x.Type == "test.account").Value;
        Assert.Equal(Guid.Parse(account), need.CreatedByAccountId);
        Assert.Equal("DRAFT", need.Status); Assert.Equal(0, need.Version);
        Assert.Equal("Partner search", need.Title);
        Assert.Equal(2, need.AssociationScopeTenantIds.Count);
        Assert.NotNull(response.Headers.Location);
        await factory.InspectAsync(async db =>
        {
            Assert.Equal(1, await db.BusinessNeeds.CountAsync());
            Assert.Equal(2, await db.BusinessNeedScopes.CountAsync());
            var message = await db.Outbox.SingleAsync();
            Assert.Equal("PENDING", message.Status); Assert.Null(message.PublishedAt);
            Assert.Equal("BizConnect.B2BNetworking.BusinessNeedCreated.v1", message.EventType);
            Assert.Equal(need.BusinessNeedId, message.AggregateId);
            Assert.DoesNotContain("Business need description", message.Payload);
        });
    }

    [Fact]
    public async Task InvalidScopeInactiveCompanyWrongOwnerAndOutboxFailure_LeaveNoPartialState()
    {
        await using var factory = new FoundationFactory(new TestClock());
        await factory.InitializeAsync();
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
        await SeedAsync(factory, company, tenant);
        using var client = Client(factory, company);
        foreach (var input in new[]
        {
            Input("ASSOCIATION_SCOPED", []), Input("ASSOCIATION_SCOPED", [Guid.Empty]),
            Input("PRIVATE") with { NeedType = "SELL" }, Input("CONNECTED_ONLY"),
            Input("PRIVATE") with { Title = " " }
        }) Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(OwnerRoute(company), input)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(OwnerRoute(company), Input("ASSOCIATION_SCOPED", [tenant, Guid.NewGuid()]))).StatusCode);
        using var other = Client(factory, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync(OwnerRoute(company), Input())).StatusCode);
        using var staff = Client(factory, company, "ASSOCIATION_ADMIN");
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync(OwnerRoute(company), Input())).StatusCode);
        var missing = Guid.NewGuid();
        using var missingClient = Client(factory, missing);
        Assert.Equal(HttpStatusCode.Forbidden, (await missingClient.PostAsJsonAsync(OwnerRoute(missing), Input())).StatusCode);
        foreach (var status in new[] { "SUSPENDED", "DEACTIVATED" })
        {
            await factory.SendAsync(FoundationFactory.Company(company, version: status == "SUSPENDED" ? 2 : 3, status: status));
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(OwnerRoute(company), Input())).StatusCode);
        }
        await factory.SendAsync(FoundationFactory.Company(company, version: 4));
        factory.Sql.FailOutboxWrites = true;
        var failed = await client.PostAsJsonAsync(OwnerRoute(company), Input("ASSOCIATION_SCOPED", [tenant]));
        factory.Sql.FailOutboxWrites = false;
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Contains("UNEXPECTED_ERROR", await failed.Content.ReadAsStringAsync());
        await factory.InspectAsync(async db =>
        {
            Assert.Empty(await db.BusinessNeeds.ToListAsync()); Assert.Empty(await db.BusinessNeedScopes.ToListAsync());
            Assert.Empty(await db.Outbox.ToListAsync());
        });
    }

    [Fact]
    public async Task Activate_RechecksMembershipIncrementsVersionAndAtomicallyAppendsOutbox()
    {
        await using var factory = new FoundationFactory(new TestClock());
        await factory.InitializeAsync();
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
        await factory.SendAsync(FoundationFactory.Company(company));
        var membership = FoundationFactory.Membership(tenant, company);
        await factory.SendAsync(membership);
        using var client = Client(factory, company);
        var need = await CreateAsync(client, company, Input("ASSOCIATION_SCOPED", [tenant]));
        await factory.SendAsync(membership with { Event = FoundationFactory.Event(), SourceVersion = 2, Status = "EXPIRED" });
        Assert.Equal(HttpStatusCode.Forbidden, (await ChangeAsync(client, company, need, "activate")).StatusCode);
        await factory.SendAsync(membership with { Event = FoundationFactory.Event(), SourceVersion = 3 });
        var active = await ReadSuccessAsync(await ChangeAsync(client, company, need, "activate"));
        Assert.Equal("ACTIVE", active.Status); Assert.Equal(1, active.Version);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(OwnerRoute(company) + "/" + need.BusinessNeedId + "/pause", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(OwnerRoute(company) + "/" + need.BusinessNeedId + "/pause", new { ExpectedVersion = -1 })).StatusCode);
        await factory.InspectAsync(async db =>
        {
            Assert.Equal(2, await db.Outbox.CountAsync());
            var message = await db.Outbox.SingleAsync(x => x.EventType.EndsWith("Activated.v1"));
            Assert.Equal("PENDING", message.Status);
            var payload = JsonSerializer.Deserialize<BusinessNeedChangedV1>(message.Payload)!;
            Assert.Equal(1, payload.Version); Assert.Equal("ACTIVE", payload.Status);
        });
    }

    [Fact]
    public async Task UpdateScopes_KeepsUnchangedAddedAtRollsBackFailureAndRejectsStaleWrites()
    {
        var clock = new TestClock();
        await using var factory = new FoundationFactory(clock);
        await factory.InitializeAsync();
        var company = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        await SeedAsync(factory, company, a, b, c);
        using var client = Client(factory, company);
        var need = await CreateAsync(client, company, Input("ASSOCIATION_SCOPED", [a, b]));
        DateTimeOffset originalAddedAt = default;
        await factory.InspectAsync(async db => originalAddedAt = (await db.BusinessNeedScopes.SingleAsync(x => x.TenantId == b)).AddedAt);
        clock.Now = clock.Now.AddHours(1);
        var update = Update(need, [b, c]);
        factory.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.PutAsJsonAsync(OwnerRoute(company) + "/" + need.BusinessNeedId, update)).StatusCode);
        factory.Sql.FailOutboxWrites = false;
        await factory.InspectAsync(async db =>
        {
            Assert.Equal(0, (await db.BusinessNeeds.SingleAsync()).Version);
            Assert.Equal(new[] { a, b }.Order(), (await db.BusinessNeedScopes.ToListAsync()).Select(x => x.TenantId).Order());
            Assert.Equal(1, await db.Outbox.CountAsync());
        });
        var updated = await ReadSuccessAsync(await client.PutAsJsonAsync(OwnerRoute(company) + "/" + need.BusinessNeedId, update));
        Assert.Equal(1, updated.Version);
        Assert.Equal(new[] { b, c }.Order(), updated.AssociationScopeTenantIds.Order());
        var stale = await client.PutAsJsonAsync(OwnerRoute(company) + "/" + need.BusinessNeedId, update with { Title = "Stale" });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("NEED_VERSION_CONFLICT", await stale.Content.ReadAsStringAsync());
        await factory.InspectAsync(async db =>
        {
            Assert.Equal(originalAddedAt, (await db.BusinessNeedScopes.SingleAsync(x => x.TenantId == b)).AddedAt);
            Assert.Equal(clock.Now, (await db.BusinessNeedScopes.SingleAsync(x => x.TenantId == c)).AddedAt);
            Assert.Equal("Updated title", (await db.BusinessNeeds.SingleAsync()).Title);
            Assert.Equal(2, await db.Outbox.CountAsync());
        });
        // Two separately tracked snapshots verify the EF concurrency token with SQLite,
        // without claiming real PostgreSQL concurrent transaction verification.
        using var firstScope = factory.Services.CreateScope();
        using var secondScope = factory.Services.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
        var second = secondScope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
        var firstNeed = await first.BusinessNeeds.Include(x => x.Scopes).SingleAsync();
        var secondNeed = await second.BusinessNeeds.Include(x => x.Scopes).SingleAsync();
        firstNeed.Update(firstNeed.Details, [b, c], 1, clock.Now);
        secondNeed.Update(secondNeed.Details, [b, c], 1, clock.Now);
        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task PauseClose_PersistLifecycleAndHistoryWithoutHardDeleteOrReopen()
    {
        await using var factory = new FoundationFactory(new TestClock());
        await factory.InitializeAsync();
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
        await SeedAsync(factory, company, tenant);
        using var client = Client(factory, company);
        var need = await CreateAsync(client, company, Input("ASSOCIATION_SCOPED", [tenant]));
        need = await ReadSuccessAsync(await ChangeAsync(client, company, need, "activate"));
        need = await ReadSuccessAsync(await ChangeAsync(client, company, need, "pause"));
        Assert.Equal("PAUSED", need.Status);
        Assert.Equal(0, (await client.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(tenant)))!.TotalCount);
        need = await ReadSuccessAsync(await ChangeAsync(client, company, need, "close"));
        Assert.Equal("CLOSED", need.Status); Assert.Equal(3, need.Version);
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync(client, company, need, "activate")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(OwnerRoute(company) + "/" + need.BusinessNeedId, Update(need, [tenant]))).StatusCode);
        await factory.InspectAsync(async db =>
        {
            Assert.Equal(1, await db.BusinessNeeds.CountAsync()); Assert.Equal(1, await db.BusinessNeedScopes.CountAsync());
            Assert.Equal(4, await db.Outbox.CountAsync()); Assert.All(await db.Outbox.ToListAsync(), x => Assert.Equal("PENDING", x.Status));
        });
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.DeleteAsync(OwnerRoute(company) + "/" + need.BusinessNeedId)).StatusCode);
    }

    [Fact]
    public async Task OwnerQueries_IncludeDraftPausedClosedExpiredAndDenyOtherCompany()
    {
        await using var factory = new FoundationFactory(new TestClock());
        await factory.InitializeAsync();
        var company = Guid.NewGuid();
        await SeedAsync(factory, company);
        using var client = Client(factory, company);
        var draft = await CreateAsync(client, company, Input());
        var paused = await CreateAsync(client, company, Input());
        paused = await ReadSuccessAsync(await ChangeAsync(client, company, paused, "activate"));
        paused = await ReadSuccessAsync(await ChangeAsync(client, company, paused, "pause"));
        var closed = await CreateAsync(client, company, Input());
        closed = await ReadSuccessAsync(await ChangeAsync(client, company, closed, "close"));
        var expired = await CreateAsync(client, company, Input());
        await factory.InspectAsync(async db =>
        {
            var tracked = await db.BusinessNeeds.SingleAsync(x => x.BusinessNeedId == expired.BusinessNeedId);
            db.Entry(tracked).Property(x => x.Status).CurrentValue = "EXPIRED";
            await db.SaveChangesAsync();
        });
        var result = await client.GetFromJsonAsync<PagedResult<BusinessNeedView>>(OwnerRoute(company));
        Assert.Equal(4, result!.TotalCount);
        Assert.Equal(new[] { "CLOSED", "DRAFT", "EXPIRED", "PAUSED" }, result.Items.Select(x => x.Status).Order());
        foreach (var need in new[] { draft, paused, closed, expired })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(OwnerRoute(company) + "/" + need.BusinessNeedId)).StatusCode);
        Assert.Equal(1, (await client.GetFromJsonAsync<PagedResult<BusinessNeedView>>(OwnerRoute(company) + "?status=EXPIRED"))!.TotalCount);
        using var other = Client(factory, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(OwnerRoute(company))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(OwnerRoute(Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(other.DefaultRequestHeaders.Authorization!.Parameter).Claims.Single(x => x.Type == "test.company").Value)) + "/" + draft.BusinessNeedId)).StatusCode);
    }

    [Fact]
    public async Task Discovery_RequiresActiveEffectiveScopedNeedAndActiveOwnerMembershipAndCompany()
    {
        var clock = new TestClock();
        await using var factory = new FoundationFactory(clock);
        await factory.InitializeAsync();
        var owner = Guid.NewGuid(); var caller = Guid.NewGuid(); var tenant = Guid.NewGuid();
        await SeedAsync(factory, owner, tenant); await SeedAsync(factory, caller, tenant);
        using var ownerClient = Client(factory, owner); using var viewer = Client(factory, caller);
        var active = await CreateActiveAsync(ownerClient, owner, Input("ASSOCIATION_SCOPED", [tenant]));
        var future = await CreateActiveAsync(ownerClient, owner, Input("PUBLIC", [tenant]) with { ValidFrom = clock.Now.AddDays(1) });
        var elapsed = await CreateActiveAsync(ownerClient, owner, Input("PUBLIC", [tenant]) with { ValidUntil = clock.Now.AddHours(1) });
        await CreateAsync(ownerClient, owner, Input("PUBLIC", [tenant]));
        clock.Now = clock.Now.AddHours(2);
        var result = await viewer.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(tenant));
        Assert.Equal(active.BusinessNeedId, Assert.Single(result!.Items).BusinessNeedId);
        foreach (var hidden in new[] { future, elapsed })
        {
            var response = await viewer.GetAsync(TenantRoute(tenant) + "/" + hidden.BusinessNeedId);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Contains("BUSINESS_NEED_NOT_FOUND", await response.Content.ReadAsStringAsync());
        }
        await factory.InspectAsync(async db => Assert.Equal("ACTIVE", (await db.BusinessNeeds.SingleAsync(x => x.BusinessNeedId == elapsed.BusinessNeedId)).Status));
        await factory.SendAsync(FoundationFactory.Company(owner, version: 2, status: "SUSPENDED"));
        Assert.Equal(0, (await viewer.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(tenant)))!.TotalCount);
        await factory.SendAsync(FoundationFactory.Company(owner, version: 3));
        await factory.InspectAsync(async db =>
        {
            var membership = await db.Memberships.SingleAsync(x => x.CompanyId == owner);
            membership.Status = "EXPIRED"; await db.SaveChangesAsync();
        });
        Assert.Equal(0, (await viewer.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(tenant)))!.TotalCount);
    }

    [Fact]
    public async Task Visibility_PrivateHiddenPublicAndCrossOptInRemainExplicitlyScoped()
    {
        await using var factory = new FoundationFactory(new TestClock());
        await factory.InitializeAsync();
        var owner = Guid.NewGuid(); var caller = Guid.NewGuid(); var tenant = Guid.NewGuid(); var outside = Guid.NewGuid();
        await SeedAsync(factory, owner, tenant); await SeedAsync(factory, caller, tenant, outside);
        using var ownerClient = Client(factory, owner); using var viewer = Client(factory, caller);
        var hidden = await CreateActiveAsync(ownerClient, owner, Input("PRIVATE", [tenant]));
        var unscopedPublic = await CreateActiveAsync(ownerClient, owner, Input("PUBLIC"));
        var cross = await CreateActiveAsync(ownerClient, owner, Input("CROSS_ASSOCIATION_OPT_IN", [tenant]));
        var publiclyScoped = await CreateActiveAsync(ownerClient, owner, Input("PUBLIC", [tenant]));
        var result = await viewer.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(tenant));
        Assert.Equal(new[] { cross.BusinessNeedId, publiclyScoped.BusinessNeedId }.Order(), result!.Items.Select(x => x.BusinessNeedId).Order());
        foreach (var need in new[] { hidden, unscopedPublic })
            Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(TenantRoute(tenant) + "/" + need.BusinessNeedId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ownerClient.GetAsync(TenantRoute(tenant) + "/" + hidden.BusinessNeedId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.GetAsync(OwnerRoute(owner) + "/" + unscopedPublic.BusinessNeedId)).StatusCode);
        Assert.Equal(0, (await viewer.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(outside)))!.TotalCount);
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(TenantRoute(outside) + "/" + cross.BusinessNeedId)).StatusCode);
        using var unrelated = Client(factory, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await unrelated.GetAsync(TenantRoute(tenant))).StatusCode);
        using var staff = Client(factory, caller, "ASSOCIATION_ADMIN");
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(TenantRoute(tenant))).StatusCode);
    }

    [Fact]
    public async Task Search_PaginatesAndFiltersAtDatabaseWithStableOrderAndSwaggerContracts()
    {
        var clock = new TestClock();
        await using var factory = new FoundationFactory(clock);
        await factory.InitializeAsync();
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
        await SeedAsync(factory, company, tenant);
        using var client = Client(factory, company);
        foreach (var title in new[] { "Alpha machinery", "Beta machinery", "Gamma machinery" })
        {
            await CreateActiveAsync(client, company, Input("ASSOCIATION_SCOPED", [tenant]) with { Title = title, NeedType = "FIND_SUPPLIER" });
            clock.Now = clock.Now.AddMinutes(1);
        }
        await CreateActiveAsync(client, company, Input("PUBLIC", [tenant]) with { Title = "Other machinery", NeedType = "SERVICE" });
        factory.Sql.Commands.Clear();
        var route = TenantRoute(tenant) + $"?keyword=MACHINERY&needType=FIND_SUPPLIER&companyId={company}&page=2&pageSize=1";
        var result = await client.GetFromJsonAsync<PagedResult<BusinessNeedView>>(route);
        Assert.Equal(3, result!.TotalCount); Assert.Equal(2, result.Page); Assert.Equal(1, result.PageSize);
        Assert.Equal("Beta machinery", Assert.Single(result.Items).Title);
        Assert.Contains(factory.Sql.Commands, sql => sql.Contains("LIMIT") && sql.Contains("OFFSET") && sql.Contains("WHERE"));
        Assert.Contains(factory.Sql.Commands, sql => sql.Contains("COUNT(*)", StringComparison.OrdinalIgnoreCase) && sql.Contains("EXISTS"));
        var mine = await client.GetFromJsonAsync<PagedResult<BusinessNeedView>>(OwnerRoute(company) + "?status=ACTIVE&needType=FIND_SUPPLIER&keyword=Beta");
        Assert.Equal(1, mine!.TotalCount);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(TenantRoute(tenant) + "?pageSize=101")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(TenantRoute(tenant) + "?needType=SELL")).StatusCode);
        var swagger = await client.GetStringAsync("/swagger/v1/swagger.json");
        Assert.Contains("/api/companies/{companyId}/b2b/needs", swagger);
        Assert.Contains("ExpectedVersion", swagger, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("FIND_SUPPLIER", swagger);
        Assert.DoesNotContain("/inbox", swagger); Assert.DoesNotContain("/outbox", swagger);
    }

    [Fact]
    public void Schema_HasEightTablesOneRestrictedInternalFkCanonicalColumnsAndVersionConcurrency()
    {
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);
        var model = db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;
        var entities = model.GetEntityTypes().Where(x => x.ClrType != typeof(TradeOpportunity) &&
            x.ClrType != typeof(TradeOpportunityRequirement) && x.ClrType != typeof(OpportunityInvitation) && x.ClrType != typeof(SavedOpportunity) &&
            x.ClrType != typeof(BusinessIntroduction) && x.ClrType != typeof(Connection) && x.ClrType != typeof(ConnectionContext) &&
            x.ClrType != typeof(ConnectionHistory)).ToArray();
        Assert.Equal(new[] { "BusinessNeed", "BusinessNeedScope", "CompanyCapabilityProjection", "CompanyIndustryProjection",
            "CompanyMembershipProjection", "CompanySearchProjection", "InboxMessage", "OutboxMessage" },
            entities.Select(x => x.GetTableName()!).Order());
        var fk = Assert.Single(entities.SelectMany(x => x.GetForeignKeys()));
        Assert.Equal(typeof(BusinessNeedScope), fk.DeclaringEntityType.ClrType);
        Assert.Equal(typeof(BusinessNeed), fk.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior);
        var need = model.FindEntityType(typeof(BusinessNeed))!;
        Assert.Equal(new[] { "BusinessNeedId", "CompanyId", "CreatedAt", "CreatedByAccountId", "Description", "NeedType",
            "Status", "Title", "UpdatedAt", "ValidFrom", "ValidUntil", "Version", "Visibility" }, need.GetProperties().Select(x => x.Name).Order());
        Assert.Equal(250, need.FindProperty("Title")!.GetMaxLength());
        Assert.Equal(40, need.FindProperty("NeedType")!.GetMaxLength());
        Assert.Equal(40, need.FindProperty("Visibility")!.GetMaxLength());
        Assert.Equal(20, need.FindProperty("Status")!.GetMaxLength());
        Assert.True(need.FindProperty("Version")!.IsConcurrencyToken);
        Assert.Equal(0L, need.FindProperty("Version")!.GetDefaultValue());
        Assert.Null(need.FindProperty("TenantId"));
        foreach (var entity in entities.Where(x => x.ClrType == typeof(BusinessNeed) || x.ClrType == typeof(BusinessNeedScope)))
            foreach (var property in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type == typeof(Guid)) Assert.Equal("uuid", property.GetColumnType());
                if (type == typeof(DateTimeOffset)) Assert.Equal("timestamp with time zone", property.GetColumnType());
                if (type == typeof(long)) Assert.Equal("bigint", property.GetColumnType());
            }
        var scope = model.FindEntityType(typeof(BusinessNeedScope))!;
        Assert.Equal(new[] { "BusinessNeedId", "TenantId" }, scope.FindPrimaryKey()!.Properties.Select(x => x.Name));
        Assert.Equal(new[] { "AddedAt", "BusinessNeedId", "TenantId" }, scope.GetProperties().Select(x => x.Name).Order());
        var migrations = db.GetService<IMigrationsAssembly>();
        Assert.Equal(2, migrations.Migrations.Count(x => x.Key.EndsWith("_InitialB2BNetworkingFoundation", StringComparison.Ordinal) ||
            x.Key.EndsWith("_AddBusinessNeeds", StringComparison.Ordinal)));
        var typeInfo = Assert.Single(migrations.Migrations, x => x.Key.EndsWith("_AddBusinessNeeds", StringComparison.Ordinal)).Value;
        var migration = migrations.CreateMigration(typeInfo, db.Database.ProviderName!);
        Assert.Equal(2, migration.UpOperations.OfType<CreateTableOperation>().Count());
        Assert.Equal(1, migration.UpOperations.OfType<CreateTableOperation>().Sum(x => x.ForeignKeys.Count));
        Assert.All(migration.UpOperations, x => Assert.IsType<CreateTableOperation>(x));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Contains("BusinessNeedScope", db.GetService<IMigrator>().GenerateScript());
    }

    private static BusinessNeedInput Input(string visibility = "PRIVATE", IReadOnlyCollection<Guid>? scopes = null) =>
        new("Need title", "Business need description", "BUY", visibility, AssociationScopeTenantIds: scopes);
    private static UpdateBusinessNeedInput Update(BusinessNeedView need, IReadOnlyCollection<Guid> scopes) =>
        new("Updated title", need.Description, need.NeedType, need.Visibility, need.Version, need.ValidFrom, need.ValidUntil, scopes);
    private static string OwnerRoute(Guid company) => $"/api/companies/{company}/b2b/needs";
    private static string TenantRoute(Guid tenant) => $"/api/tenants/{tenant}/b2b/needs";
    private static HttpClient Client(FoundationFactory factory, Guid company, string role = "BUSINESS_OWNER")
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company, role: role));
        return client;
    }
    private static async Task SeedAsync(FoundationFactory factory, Guid company, params Guid[] tenants)
    {
        await factory.SendAsync(FoundationFactory.Company(company));
        foreach (var tenant in tenants) await factory.SendAsync(FoundationFactory.Membership(tenant, company));
    }
    private static async Task<BusinessNeedView> CreateAsync(HttpClient client, Guid company, BusinessNeedInput input)
    {
        var response = await client.PostAsJsonAsync(OwnerRoute(company), input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BusinessNeedView>())!;
    }
    private static async Task<BusinessNeedView> CreateActiveAsync(HttpClient client, Guid company, BusinessNeedInput input)
    {
        var created = await CreateAsync(client, company, input);
        return await ReadSuccessAsync(await ChangeAsync(client, company, created, "activate"));
    }
    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, Guid company, BusinessNeedView need, string action) =>
        client.PostAsJsonAsync(OwnerRoute(company) + "/" + need.BusinessNeedId + "/" + action, new BusinessNeedVersionInput(need.Version));
    private static async Task<BusinessNeedView> ReadSuccessAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BusinessNeedView>())!;
    }
    private sealed class TestClock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 7, 10, 0, 0, TimeSpan.Zero);
        public DateTimeOffset UtcNow => Now;
    }
}
