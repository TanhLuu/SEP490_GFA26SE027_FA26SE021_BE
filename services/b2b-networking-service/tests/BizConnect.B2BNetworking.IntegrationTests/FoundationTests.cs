using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.API.Security;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class FoundationTests
{
    [Fact]
    public async Task Service_BootsWithLivenessReadinessAndReadOnlySwagger()
    {
        await using var factory = new FoundationFactory();
        await factory.InitializeAsync();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
        var swagger = await client.GetStringAsync("/swagger/v1/swagger.json");
        Assert.Contains("/api/tenants/{tenantId}/b2b/companies", swagger);
        Assert.Contains("Bearer", swagger);
        Assert.DoesNotContain("UpsertCompany", swagger);
        Assert.DoesNotContain("/projections", swagger);
    }

    [Fact]
    public async Task Directory_RequiresValidatedJwtAndTrustedActor()
    {
        await using var factory = new FoundationFactory();
        await factory.InitializeAsync();
        using var client = factory.CreateClient();
        var route = Route(Guid.NewGuid());
        client.DefaultRequestHeaders.Add("X-Company-Id", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(route)).StatusCode);
        foreach (var token in new[]
        {
            FoundationFactory.Token(Guid.NewGuid(), issuer: "wrong"),
            FoundationFactory.Token(Guid.NewGuid(), audience: "wrong"),
            FoundationFactory.Token(Guid.NewGuid(), expired: true),
            FoundationFactory.Token(Guid.NewGuid(), key: "another-test-signing-key-at-least-32-bytes"),
            FoundationFactory.Token(Guid.NewGuid(), includeAccount: false)
        })
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await client.GetAsync(route);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
        var context = new DefaultHttpContext
        {
            User = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity([new("test.account", Guid.NewGuid().ToString())], "test"))
        };
        Assert.Null(new HttpCurrentActor(new HttpContextAccessor { HttpContext = context },
            new ActorContractOptions { AccountIdClaim = "test.account", Verified = false }).AccountId);
    }

    [Fact]
    public async Task TrustedCompanyCommand_PersistsProjectionAndProcessedInbox()
    {
        await using var factory = new FoundationFactory();
        await factory.InitializeAsync();
        var command = FoundationFactory.Company(Guid.NewGuid(), "Projected company");
        Assert.Equal(ProjectionResult.Processed, await factory.SendAsync(command));
        await factory.InspectAsync(async db =>
        {
            Assert.Equal("Projected company", (await db.Companies.SingleAsync()).DisplayName);
            var inbox = await db.Inbox.SingleAsync();
            Assert.Equal(command.Event.EventId, inbox.EventId);
            Assert.Equal("PROCESSED", inbox.Status);
            Assert.NotNull(inbox.ProcessedAt);
            Assert.Equal(0, inbox.RetryCount);
            Assert.Empty(await db.Outbox.ToListAsync());
        });
    }

    [Fact]
    public async Task DuplicateEventId_DoesNotApplySecondProjectionEffect()
    {
        await using var factory = new FoundationFactory();
        await factory.InitializeAsync();
        var command = FoundationFactory.Company(Guid.NewGuid(), "Original");
        await factory.SendAsync(command);
        Assert.Equal(ProjectionResult.Duplicate, await factory.SendAsync(command with { DisplayName = "Duplicate", SourceVersion = 20 }));
        await factory.InspectAsync(async db =>
        {
            Assert.Equal("Original", (await db.Companies.SingleAsync()).DisplayName);
            Assert.Equal(1, await db.Inbox.CountAsync());
        });
    }

    [Fact]
    public async Task NewerThenStaleOrEqualCompanyEvent_RetainsNewerProjection()
    {
        await using var factory = new FoundationFactory();
        await factory.InitializeAsync();
        var company = Guid.NewGuid();
        await factory.SendAsync(FoundationFactory.Company(company, "Newest", 5));
        await factory.SendAsync(FoundationFactory.Company(company, "Stale", 4));
        await factory.SendAsync(FoundationFactory.Company(company, "Equal", 5));
        await factory.InspectAsync(async db =>
        {
            Assert.Equal("Newest", (await db.Companies.SingleAsync()).DisplayName);
            Assert.Equal(5, (await db.Companies.SingleAsync()).SourceVersion);
            Assert.Equal(3, await db.Inbox.CountAsync());
        });
    }

    [Fact]
    public async Task RelatedProjections_ReplaceVersionGuardRedactAndOutboxPersistsWithoutTransport()
    {
        await using var factory = new FoundationFactory();
        await factory.InitializeAsync();
        var company = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var membership = FoundationFactory.Membership(tenant, company, version: 3);
        await factory.SendAsync(membership);
        await factory.SendAsync(membership with { Event = FoundationFactory.Event(), SourceVersion = 2, Status = "EXPIRED", TenantId = Guid.NewGuid() });
        await factory.SendAsync(new ReplaceCompanyIndustryProjectionCommand(FoundationFactory.Event(), company, [new(Guid.NewGuid(), "Old", true)]));
        var industry = Guid.NewGuid();
        await factory.SendAsync(new ReplaceCompanyIndustryProjectionCommand(FoundationFactory.Event(), company, [new(industry, "Technology", true)]));
        var capability = new UpsertCompanyCapabilityProjectionCommand(FoundationFactory.Event(), Guid.NewGuid(), company,
            "Public capability", "Allowed", "PUBLIC", "ACTIVE", 3, DateTimeOffset.UtcNow);
        await factory.SendAsync(capability);
        await factory.SendAsync(capability with { Event = FoundationFactory.Event(), SourceVersion = 2, Name = "Stale" });
        await factory.SendAsync(capability with
        {
            Event = FoundationFactory.Event(),
            SourceVersion = 4,
            Name = "Private secret",
            Description = "Must not persist",
            VisibilityLevel = "PRIVATE"
        });
        await factory.SendAsync(capability with { Event = FoundationFactory.Event(), SourceVersion = 3 });
        await factory.InspectAsync(async db =>
        {
            var storedMembership = await db.Memberships.SingleAsync();
            Assert.Equal(tenant, storedMembership.TenantId);
            Assert.Equal("ACTIVE", storedMembership.Status);
            Assert.Equal(3, storedMembership.SourceVersion);
            Assert.Equal(industry, (await db.Industries.SingleAsync()).IndustryId);
            var storedCapability = await db.Capabilities.SingleAsync();
            Assert.Equal("[redacted]", storedCapability.Name);
            Assert.Equal("", storedCapability.Description);
            Assert.Equal("ARCHIVED", storedCapability.Status);
            Assert.Equal(4, storedCapability.SourceVersion);
            // A synthetic outbox event exists only in this test.
            var message = new OutboxMessage { EventId = Guid.NewGuid(), EventType = "test.outbox", PayloadVersion = 1, OccurredAt = DateTimeOffset.UtcNow };
            var outbox = new OutboxRepository(db, new SystemClock());
            await outbox.AddAsync(message, default);
            await db.SaveChangesAsync();
            await outbox.MarkFailedAsync(message.EventId, default);
            Assert.Equal(1, message.RetryCount);
            Assert.Equal("OUTBOX_PUBLISH_FAILED", message.LastError);
            await outbox.MarkPublishedAsync(message.EventId, default);
            var published = message.PublishedAt;
            await outbox.MarkFailedAsync(message.EventId, default);
            await outbox.MarkPublishedAsync(message.EventId, default);
            Assert.Equal("PUBLISHED", message.Status);
            Assert.Equal(published, message.PublishedAt);
        });
        using var scope = factory.Services.CreateScope();
        Assert.Null(scope.ServiceProvider.GetService<IOutboxPublisher>());
    }

    [Fact]
    public async Task Search_FiltersAndPaginatesInDatabaseWithStableMetadata()
    {
        await using var factory = new FoundationFactory();
        await factory.InitializeAsync();
        var tenant = Guid.NewGuid();
        var caller = Guid.NewGuid();
        await factory.SendAsync(FoundationFactory.Membership(tenant, caller));
        var industry = Guid.NewGuid();
        var capabilityIds = new List<Guid>();
        foreach (var name in new[] { "Alpha tools", "Beta tools", "Gamma tools" })
        {
            var company = Guid.NewGuid();
            await factory.SendAsync(FoundationFactory.Company(company, name));
            await factory.SendAsync(FoundationFactory.Membership(tenant, company));
            await factory.SendAsync(new ReplaceCompanyIndustryProjectionCommand(FoundationFactory.Event(), company, [new(industry, "Engineering", true)]));
            var capability = Guid.NewGuid();
            capabilityIds.Add(capability);
            await factory.SendAsync(new UpsertCompanyCapabilityProjectionCommand(FoundationFactory.Event(), capability, company,
                "Precision machining", "Allowed", "PUBLIC", "ACTIVE", 1, DateTimeOffset.UtcNow));
        }
        using var client = AuthorizedClient(factory, caller);
        factory.Sql.Commands.Clear();
        var result = await client.GetFromJsonAsync<PagedResult<CompanyView>>(Route(tenant) +
            $"?keyword=TOOLS&industryId={industry}&capabilityKeyword=machining&page=2&pageSize=1");
        Assert.NotNull(result);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(2, result.Page);
        Assert.Equal(1, result.PageSize);
        Assert.Equal("Beta tools", Assert.Single(result.Items).DisplayName);
        Assert.Single(result.Items[0].Capabilities);
        Assert.Single(result.Items[0].Industries);
        Assert.Contains(factory.Sql.Commands, sql => sql.Contains("WHERE") && sql.Contains("LIMIT") && sql.Contains("OFFSET"));
        Assert.Contains(factory.Sql.Commands, sql => sql.Contains("COUNT(*)", StringComparison.OrdinalIgnoreCase) && sql.Contains("EXISTS"));
        var filtered = await client.GetFromJsonAsync<PagedResult<CompanyView>>(Route(tenant) + $"?capabilityId={capabilityIds[0]}");
        Assert.Equal(1, filtered!.TotalCount);
    }

    [Fact]
    public async Task TenantAndVisibility_RestrictListDetailFiltersAndCallerMembership()
    {
        await using var factory = new FoundationFactory();
        await factory.InitializeAsync();
        var tenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        var caller = Guid.NewGuid();
        await factory.SendAsync(FoundationFactory.Membership(tenant, caller));
        await factory.SendAsync(FoundationFactory.Company(caller, "Own private", visibility: "PRIVATE"));
        var denied = new List<Guid>();
        foreach (var rule in new[] { ("PRIVATE", "ACTIVE"), ("CONNECTED_ONLY", "ACTIVE"), ("PUBLIC", "SUSPENDED"), ("UNKNOWN", "ACTIVE") })
        {
            var company = Guid.NewGuid();
            denied.Add(company);
            await factory.SendAsync(FoundationFactory.Company(company, visibility: rule.Item1, status: rule.Item2));
            await factory.SendAsync(FoundationFactory.Membership(tenant, company));
        }
        var outside = Guid.NewGuid();
        denied.Add(outside);
        await factory.SendAsync(FoundationFactory.Company(outside));
        await factory.SendAsync(FoundationFactory.Membership(otherTenant, outside));
        var visible = Guid.NewGuid();
        await factory.SendAsync(FoundationFactory.Company(visible, "Member profile", visibility: "MEMBERS_ONLY"));
        await factory.SendAsync(FoundationFactory.Membership(tenant, visible));
        var hiddenCapability = Guid.NewGuid();
        await factory.SendAsync(new UpsertCompanyCapabilityProjectionCommand(FoundationFactory.Event(), hiddenCapability, visible,
            "Private keyword", "Secret", "PRIVATE", "ACTIVE", 1, DateTimeOffset.UtcNow));
        using var client = AuthorizedClient(factory, caller);
        var result = await client.GetFromJsonAsync<PagedResult<CompanyView>>(Route(tenant));
        Assert.Equal(2, result!.TotalCount);
        Assert.All(result.Items, item => Assert.Empty(item.Capabilities));
        foreach (var company in denied)
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Route(tenant) + "/" + company)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Route(tenant) + "/" + caller)).StatusCode);
        var hiddenFilter = await client.GetFromJsonAsync<PagedResult<CompanyView>>(Route(tenant) + $"?capabilityId={hiddenCapability}");
        Assert.Equal(0, hiddenFilter!.TotalCount);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Route(otherTenant))).StatusCode);
        using var association = AuthorizedClient(factory, caller, "ASSOCIATION_ADMIN");
        var forbidden = await association.GetAsync(Route(tenant));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Contains("B2B_PERMISSION_CATALOG_DEPENDENCY", await forbidden.Content.ReadAsStringAsync());
        using var unrelated = AuthorizedClient(factory, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await unrelated.GetAsync(Route(tenant))).StatusCode);
    }

    [Fact]
    public void PostgreSqlModelAndMigration_ContainExactlySixTablesWithoutForeignKeysOrDrift()
    {
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);
        var model = db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;
        var entities = model.GetEntityTypes().Where(x => x.ClrType == typeof(CompanySearchProjection) ||
            x.ClrType == typeof(CompanyIndustryProjection) || x.ClrType == typeof(CompanyCapabilityProjection) ||
            x.ClrType == typeof(CompanyMembershipProjection) || x.ClrType == typeof(InboxMessage) || x.ClrType == typeof(OutboxMessage)).ToArray();
        Assert.Equal(new[] { "CompanyCapabilityProjection", "CompanyIndustryProjection", "CompanyMembershipProjection",
            "CompanySearchProjection", "InboxMessage", "OutboxMessage" }, entities.Select(x => x.GetTableName()!).Order().ToArray());
        Assert.All(entities, entity => Assert.Empty(entity.GetForeignKeys()));
        var industry = model.FindEntityType(typeof(CompanyIndustryProjection))!;
        Assert.Equal(new[] { "CompanyId", "IndustryId" }, industry.FindPrimaryKey()!.Properties.Select(x => x.Name));
        Assert.Null(industry.FindProperty("SourceVersion"));
        Assert.Null(model.FindEntityType(typeof(CompanySearchProjection))!.FindProperty("Region"));
        foreach (var entity in entities)
            foreach (var property in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type == typeof(Guid)) Assert.Equal("uuid", property.GetColumnType());
                if (type == typeof(DateTimeOffset)) Assert.Equal("timestamp with time zone", property.GetColumnType());
                if (type == typeof(long)) Assert.Equal("bigint", property.GetColumnType());
                if (property.Name == "Payload") Assert.Equal("jsonb", property.GetColumnType());
                if (property.Name == "RetryCount") Assert.Equal(0, property.GetDefaultValue());
            }
        Assert.Equal(255, model.FindEntityType(typeof(CompanySearchProjection))!.FindProperty("DisplayName")!.GetMaxLength());
        Assert.Equal(500, model.FindEntityType(typeof(CompanySearchProjection))!.FindProperty("LogoObjectKey")!.GetMaxLength());
        Assert.Contains(model.FindEntityType(typeof(CompanyCapabilityProjection))!.GetIndexes(), x => x.Properties.Single().Name == "CompanyId");
        Assert.Contains(model.FindEntityType(typeof(InboxMessage))!.GetIndexes(), x => x.Properties.Single().Name == "ReceivedAt");
        Assert.Contains(model.FindEntityType(typeof(OutboxMessage))!.GetIndexes(), x => x.Properties.Single().Name == "OccurredAt");
        var migrations = db.GetService<IMigrationsAssembly>();
        var migrationType = Assert.Single(migrations.Migrations, x => x.Key.EndsWith("_InitialB2BNetworkingFoundation", StringComparison.Ordinal)).Value;
        var migration = migrations.CreateMigration(migrationType, db.Database.ProviderName!);
        Assert.Equal(6, migration.UpOperations.OfType<CreateTableOperation>().Count());
        Assert.All(migration.UpOperations.OfType<CreateTableOperation>(), x => Assert.Empty(x.ForeignKeys));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Contains("CREATE TABLE", db.GetService<IMigrator>().GenerateScript());
    }

    [Fact]
    public async Task TransactionRollbackAndProblemDetails_DoNotLeakSensitiveData()
    {
        await using var factory = new FoundationFactory();
        await factory.InitializeAsync();
        var envelope = FoundationFactory.Event();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
            var processor = scope.ServiceProvider.GetRequiredService<IIntegrationEventProcessor>();
            await Assert.ThrowsAsync<InvalidOperationException>(() => processor.ProcessAsync(envelope, async ct =>
            {
                db.Companies.Add(new CompanySearchProjection
                {
                    CompanyId = Guid.NewGuid(),
                    DisplayName = "Rolled back",
                    ProfileVisibility = "PUBLIC",
                    Status = "ACTIVE",
                    UpdatedAt = DateTimeOffset.UtcNow
                });
                await db.SaveChangesAsync(ct);
                throw new InvalidOperationException("Sensitive SQL payload credential");
            }, default));
        }
        await factory.InspectAsync(async db => { Assert.Empty(await db.Companies.ToListAsync()); Assert.Empty(await db.Inbox.ToListAsync()); });
        Assert.Equal(ProjectionResult.Processed, await factory.SendAsync(FoundationFactory.Company(Guid.NewGuid(), eventId: envelope.EventId)));
        var tenant = Guid.NewGuid();
        var caller = Guid.NewGuid();
        await factory.SendAsync(FoundationFactory.Membership(tenant, caller));
        using var client = AuthorizedClient(factory, caller);
        var bad = await client.GetAsync(Route(tenant) + "?pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("application/problem+json", bad.Content.Headers.ContentType?.MediaType);
        Assert.Contains("INVALID_PAGINATION", await bad.Content.ReadAsStringAsync());
        await factory.InspectAsync(db => db.Database.EnsureDeletedAsync());
        var unexpected = await client.GetAsync(Route(tenant));
        Assert.Equal(HttpStatusCode.InternalServerError, unexpected.StatusCode);
        var problem = await unexpected.Content.ReadAsStringAsync();
        Assert.Contains("UNEXPECTED_ERROR", problem);
        Assert.DoesNotContain("SQL", problem);
        Assert.DoesNotContain("stack", problem, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Data Source", problem);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    private static string Route(Guid tenant) => $"/api/tenants/{tenant}/b2b/companies";
    private static HttpClient AuthorizedClient(FoundationFactory factory, Guid company, string role = "BUSINESS_OWNER")
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company, role: role));
        return client;
    }
}
