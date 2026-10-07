using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.API.Controllers;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Opportunities;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class OpportunityTests
{
    [Fact]
    public async Task Create_DraftRequirementsTrustedAssociationAndTenantBoundaryAreAtomic()
    {
        await using var factory = Factory();
        await factory.InitializeAsync();
        var tenant = Guid.NewGuid();
        using var admin = Manager(factory, tenant);
        var opportunity = await CreateAsync(admin, tenant, Input() with
        { Requirements = [new("CAPABILITY", "  CNC  ", true), new("CAPABILITY", "  CNC  ", true)] });
        Assert.Equal(tenant, opportunity.TenantId); Assert.Equal("DRAFT", opportunity.Status);
        Assert.NotEqual(Guid.Empty, opportunity.CreatedByAccountId);
        Assert.Equal("CNC", Assert.Single(opportunity.Requirements).RequirementText);
        await factory.InspectAsync(async db =>
        {
            Assert.Equal(1, await db.TradeOpportunities.CountAsync());
            Assert.Equal(1, await db.TradeOpportunityRequirements.CountAsync());
            Assert.Equal("PENDING", (await db.Outbox.SingleAsync()).Status);
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync(Route(Guid.NewGuid()), Input())).StatusCode);
        using var owner = Business(factory, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(Route(tenant), Input())).StatusCode);
        using var noPermission = Manager(factory, tenant, staff: true, permission: false);
        Assert.Equal(HttpStatusCode.Forbidden, (await noPermission.PostAsJsonAsync(Route(tenant), Input())).StatusCode);
        using var staff = Manager(factory, tenant, staff: true);
        Assert.Equal(HttpStatusCode.Created, (await staff.PostAsJsonAsync(Route(tenant), Input())).StatusCode);
        var managed = await admin.GetFromJsonAsync<PagedResult<TradeOpportunityView>>(Route(tenant) + "/management?status=DRAFT");
        Assert.Equal(2, managed!.TotalCount);
        // Even with synthetic validated claims, the default production boundary denies the absent IAM contract.
        await using var productionBoundary = new FoundationFactory(new TestClock());
        await productionBoundary.InitializeAsync();
        using var blocked = Manager(productionBoundary, tenant);
        var unavailable = await blocked.PostAsJsonAsync(Route(tenant), Input());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Contains("B2B_PERMISSION_CATALOG_DEPENDENCY", await unavailable.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ValidationAndRequirementReplacement_RollBackParentChildrenAndOutboxOnFailure()
    {
        await using var factory = Factory(); await factory.InitializeAsync();
        var tenant = Guid.NewGuid(); using var admin = Manager(factory, tenant);
        foreach (var input in new[] { Input() with { Requirements = [new("UNKNOWN", "Invalid")] },
            Input() with { Requirements = [new("OTHER", " ")] }, Input() with { SourceType = "UNKNOWN" },
            Input() with { Visibility = "PUBLIC" } })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Route(tenant), input)).StatusCode);
        factory.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await admin.PostAsJsonAsync(Route(tenant), Input() with { Requirements = [new("OTHER", "A")] })).StatusCode);
        factory.Sql.FailOutboxWrites = false;
        await factory.InspectAsync(async db =>
        { Assert.Empty(await db.TradeOpportunities.ToListAsync()); Assert.Empty(await db.TradeOpportunityRequirements.ToListAsync()); Assert.Empty(await db.Outbox.ToListAsync()); });
        var opportunity = await CreateAsync(admin, tenant, Input() with { Requirements = [new("OTHER", "Retained"), new("MARKET", "Removed")] });
        var retained = opportunity.Requirements.Single(x => x.RequirementType == "OTHER").RequirementId;
        var update = Input() with { Title = "Changed", Requirements = [new("OTHER", "Retained"), new("INDUSTRY", "New")] };
        factory.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await admin.PutAsJsonAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId, update)).StatusCode);
        factory.Sql.FailOutboxWrites = false;
        var original = await admin.GetFromJsonAsync<TradeOpportunityView>(Route(tenant) + "/management/" + opportunity.TradeOpportunityId);
        Assert.Equal("Opportunity title", original!.Title); Assert.Contains(original.Requirements, x => x.RequirementType == "MARKET");
        var updated = await ReadAsync<TradeOpportunityView>(await admin.PutAsJsonAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId, update));
        Assert.Equal(retained, updated.Requirements.Single(x => x.RequirementType == "OTHER").RequirementId);
        Assert.Equal(2, updated.Requirements.Count); Assert.DoesNotContain(updated.Requirements, x => x.RequirementType == "MARKET");
        await factory.InspectAsync(async db => Assert.Equal(2, await db.Outbox.CountAsync()));
    }

    [Fact]
    public async Task Lifecycle_OpenCloseCancelIsExplicitAndHistoricalManagementIsTenantScoped()
    {
        await using var factory = Factory(); await factory.InitializeAsync();
        var tenant = Guid.NewGuid(); using var admin = Manager(factory, tenant);
        var opportunity = await CreateAsync(admin, tenant, Input());
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync(admin, tenant, opportunity, "close")).StatusCode);
        opportunity = await ReadAsync<TradeOpportunityView>(await ChangeAsync(admin, tenant, opportunity, "open"));
        opportunity = await ReadAsync<TradeOpportunityView>(await ChangeAsync(admin, tenant, opportunity, "close"));
        Assert.Equal("CLOSED", opportunity.Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync(admin, tenant, opportunity, "open")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId, Input())).StatusCode);
        foreach (var opened in new[] { false, true })
        {
            var cancelled = await CreateAsync(admin, tenant, Input());
            if (opened) cancelled = await ReadAsync<TradeOpportunityView>(await ChangeAsync(admin, tenant, cancelled, "open"));
            cancelled = await ReadAsync<TradeOpportunityView>(await ChangeAsync(admin, tenant, cancelled, "cancel"));
            Assert.Equal("CANCELLED", cancelled.Status);
        }
        Assert.Equal(3, (await admin.GetFromJsonAsync<PagedResult<TradeOpportunityView>>(Route(tenant) + "/management"))!.TotalCount);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Route(Guid.NewGuid()) + "/management")).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await admin.DeleteAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId)).StatusCode);
        await factory.InspectAsync(async db => Assert.Equal(3, await db.TradeOpportunities.CountAsync()));
        var swagger = await admin.GetStringAsync("/swagger/v1/swagger.json");
        Assert.Contains("EXTERNAL_BUYER", swagger); Assert.Contains("INVITED_ONLY", swagger);
        Assert.Contains("/api/companies/{companyId}/b2b/saved-opportunities", swagger);
        Assert.DoesNotContain("OpportunityInterest", swagger);
    }

    [Fact]
    public async Task MembersOnly_DiscoveryRequiresEligibleTenantAndFiltersPaginatesAtDatabase()
    {
        var clock = new TestClock(); await using var factory = Factory(clock); await factory.InitializeAsync();
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); await SeedAsync(factory, company, tenant);
        using var admin = Manager(factory, tenant); using var viewer = Business(factory, company);
        foreach (var title in new[] { "Alpha machinery", "Beta machinery", "Gamma machinery" })
        {
            await OpenAsync(admin, tenant, Input() with { Title = title, SourceType = "TRADE_FAIR" });
            clock.Now = clock.Now.AddMinutes(1);
        }
        await CreateAsync(admin, tenant, Input() with { Title = "Draft machinery" });
        factory.Sql.Commands.Clear();
        var result = await viewer.GetFromJsonAsync<PagedResult<TradeOpportunityView>>(Route(tenant) + "?keyword=MACHINERY&sourceType=TRADE_FAIR&page=2&pageSize=1");
        Assert.Equal(3, result!.TotalCount); Assert.Equal("Beta machinery", Assert.Single(result.Items).Title);
        Assert.Contains(factory.Sql.Commands, sql => sql.Contains("WHERE") && sql.Contains("LIMIT") && sql.Contains("OFFSET"));
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync(Route(Guid.NewGuid()))).StatusCode);
        using var nonMember = Business(factory, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await nonMember.GetAsync(Route(tenant))).StatusCode);
        await factory.SendAsync(FoundationFactory.Company(company, version: 2, status: "SUSPENDED"));
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync(Route(tenant))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(Route(tenant) + "/management?sourceType=BAD")).StatusCode);
    }

    [Fact]
    public async Task InvitedOnly_PendingAcceptedCanViewUninvitedDeclinedAndCancelledCannot()
    {
        await using var factory = Factory(); await factory.InitializeAsync();
        var tenant = Guid.NewGuid(); var invited = Guid.NewGuid(); var other = Guid.NewGuid();
        await SeedAsync(factory, invited, tenant); await SeedAsync(factory, other, tenant);
        using var admin = Manager(factory, tenant); using var viewer = Business(factory, invited); using var uninvited = Business(factory, other);
        var opportunity = await OpenAsync(admin, tenant, Input("INVITED_ONLY"));
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId)).StatusCode);
        var invitation = await InviteAsync(admin, tenant, opportunity, invited);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await uninvited.GetAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId)).StatusCode);
        await ReadAsync<InvitationView>(await RespondAsync(viewer, invited, invitation, "accept"));
        Assert.Equal(1, (await viewer.GetFromJsonAsync<PagedResult<TradeOpportunityView>>(Route(tenant)))!.TotalCount);
        var declinedOpportunity = await OpenAsync(admin, tenant, Input("INVITED_ONLY"));
        var declined = await InviteAsync(admin, tenant, declinedOpportunity, invited);
        await ReadAsync<InvitationView>(await RespondAsync(viewer, invited, declined, "decline"));
        var cancelledOpportunity = await OpenAsync(admin, tenant, Input("INVITED_ONLY"));
        var cancelled = await InviteAsync(admin, tenant, cancelledOpportunity, invited);
        await ReadAsync<InvitationView>(await admin.PostAsync(Route(tenant) + "/" + cancelledOpportunity.TradeOpportunityId + "/invitations/" + cancelled.OpportunityInvitationId + "/cancel", null));
        foreach (var hidden in new[] { declinedOpportunity, cancelledOpportunity })
            Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(Route(tenant) + "/" + hidden.TradeOpportunityId)).StatusCode);
        Assert.Equal(3, (await viewer.GetFromJsonAsync<PagedResult<InvitationView>>(Invitations(invited)))!.TotalCount);
    }

    [Fact]
    public async Task Invite_DuplicateHasStable409AndTargetEligibilityAndAtomicOutboxAreRequired()
    {
        await using var factory = Factory(); await factory.InitializeAsync();
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); await SeedAsync(factory, company, tenant);
        using var admin = Manager(factory, tenant);
        var opportunity = await OpenAsync(admin, tenant, Input("INVITED_ONLY"));
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId + "/invitations", new InviteCompanyInput(Guid.NewGuid()))).StatusCode);
        factory.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await admin.PostAsJsonAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId + "/invitations", new InviteCompanyInput(company))).StatusCode);
        factory.Sql.FailOutboxWrites = false;
        await factory.InspectAsync(async db => Assert.Empty(await db.OpportunityInvitations.ToListAsync()));
        await InviteAsync(admin, tenant, opportunity, company);
        var duplicate = await admin.PostAsJsonAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId + "/invitations", new InviteCompanyInput(company));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var problem = await duplicate.Content.ReadAsStringAsync();
        Assert.Contains("DUPLICATE_OPPORTUNITY_INVITATION", problem); Assert.DoesNotContain("IX_", problem);
        await factory.InspectAsync(async db => { Assert.Equal(1, await db.OpportunityInvitations.CountAsync()); Assert.Equal(3, await db.Outbox.CountAsync()); });
    }

    [Fact]
    public async Task InvitationResponse_RequiresInvitedOwnerAndPendingStateRollsBackAndCreatesNoConnection()
    {
        await using var factory = Factory(); await factory.InitializeAsync();
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var other = Guid.NewGuid();
        await SeedAsync(factory, company, tenant); await SeedAsync(factory, other, tenant);
        using var admin = Manager(factory, tenant); using var viewer = Business(factory, company); using var wrong = Business(factory, other);
        var opportunity = await OpenAsync(admin, tenant, Input("INVITED_ONLY"));
        var invitation = await InviteAsync(admin, tenant, opportunity, company);
        Assert.Equal(HttpStatusCode.Forbidden, (await RespondAsync(wrong, company, invitation, "accept")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await RespondAsync(wrong, other, invitation, "accept")).StatusCode);
        factory.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await RespondAsync(viewer, company, invitation, "accept")).StatusCode);
        factory.Sql.FailOutboxWrites = false;
        await factory.InspectAsync(async db => { var stored = await db.OpportunityInvitations.SingleAsync(); Assert.Equal("PENDING", stored.Status); Assert.Null(stored.RespondedAt); });
        var accepted = await ReadAsync<InvitationView>(await RespondAsync(viewer, company, invitation, "accept"));
        Assert.Equal("ACCEPTED", accepted.Status); Assert.NotNull(accepted.RespondedAt);
        Assert.Equal(HttpStatusCode.Conflict, (await RespondAsync(viewer, company, invitation, "decline")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId + "/invitations/" + invitation.OpportunityInvitationId + "/cancel", null)).StatusCode);
        await factory.InspectAsync(async db =>
        {
            Assert.Equal(4, await db.Outbox.CountAsync());
            Assert.Empty(await db.Connections.ToListAsync());
        });
    }

    [Fact]
    public async Task Bookmarks_ValidateBothObjectsRejectDuplicatesAndPrivateDataAndRecheckListVisibility()
    {
        await using var factory = Factory(); await factory.InitializeAsync();
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var ownerCompany = Guid.NewGuid();
        await SeedAsync(factory, company, tenant); await SeedAsync(factory, ownerCompany, tenant);
        using var admin = Manager(factory, tenant); using var viewer = Business(factory, company); using var owner = Business(factory, ownerCompany);
        var opportunity = await OpenAsync(admin, tenant, Input());
        var opportunitySaved = await SaveAsync(viewer, company, "TRADE_OPPORTUNITY", opportunity.TradeOpportunityId);
        var needResponse = await owner.PostAsJsonAsync($"/api/companies/{ownerCompany}/b2b/needs",
            new BusinessNeedInput("Shared need", "Description", "BUY", "ASSOCIATION_SCOPED", AssociationScopeTenantIds: [tenant]));
        Assert.Equal(HttpStatusCode.Created, needResponse.StatusCode);
        var need = (await needResponse.Content.ReadFromJsonAsync<Application.BusinessNeeds.BusinessNeedView>())!;
        var activeNeed = await ReadAsync<Application.BusinessNeeds.BusinessNeedView>(await owner.PostAsJsonAsync(
            $"/api/companies/{ownerCompany}/b2b/needs/{need.BusinessNeedId}/activate", new BusinessNeedVersionInput(need.Version)));
        await SaveAsync(viewer, company, "BUSINESS_NEED", need.BusinessNeedId);
        var duplicate = await viewer.PostAsJsonAsync(Saved(company), new SavedOpportunityInput("TRADE_OPPORTUNITY", opportunity.TradeOpportunityId));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await viewer.PostAsJsonAsync(Saved(company), new SavedOpportunityInput("COMPANY", company))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.PostAsJsonAsync(Saved(company), new SavedOpportunityInput("BUSINESS_NEED", Guid.NewGuid()))).StatusCode);
        var privateResponse = await owner.PostAsJsonAsync($"/api/companies/{ownerCompany}/b2b/needs", new BusinessNeedInput("Private", "Secret", "BUY", "PRIVATE"));
        var privateNeed = (await privateResponse.Content.ReadFromJsonAsync<Application.BusinessNeeds.BusinessNeedView>())!;
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.PostAsJsonAsync(Saved(company), new SavedOpportunityInput("BUSINESS_NEED", privateNeed.BusinessNeedId))).StatusCode);
        var hiddenOpportunity = await OpenAsync(admin, tenant, Input("INVITED_ONLY"));
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.PostAsJsonAsync(Saved(company), new SavedOpportunityInput("TRADE_OPPORTUNITY", hiddenOpportunity.TradeOpportunityId))).StatusCode);
        var result = await viewer.GetFromJsonAsync<PagedResult<SavedOpportunityView>>(Saved(company));
        Assert.Equal(2, result!.TotalCount); Assert.All(result.Items, x => Assert.False(string.IsNullOrWhiteSpace(x.Title)));
        Assert.Equal(1, (await viewer.GetFromJsonAsync<PagedResult<SavedOpportunityView>>(Saved(company) + "?objectType=BUSINESS_NEED&pageSize=1"))!.TotalCount);
        using var anotherAccount = Business(factory, company);
        Assert.Equal(HttpStatusCode.NotFound, (await anotherAccount.DeleteAsync(Saved(company) + "/" + opportunitySaved.SavedOpportunityId)).StatusCode);
        Assert.Equal(0, (await anotherAccount.GetFromJsonAsync<PagedResult<SavedOpportunityView>>(Saved(company)))!.TotalCount);
        await ReadAsync<TradeOpportunityView>(await ChangeAsync(admin, tenant, opportunity, "close"));
        await ReadAsync<Application.BusinessNeeds.BusinessNeedView>(await owner.PostAsJsonAsync(
            $"/api/companies/{ownerCompany}/b2b/needs/{need.BusinessNeedId}/pause", new BusinessNeedVersionInput(activeNeed.Version)));
        Assert.Equal(0, (await viewer.GetFromJsonAsync<PagedResult<SavedOpportunityView>>(Saved(company)))!.TotalCount);
        Assert.Equal(HttpStatusCode.NoContent, (await viewer.DeleteAsync(Saved(company) + "/" + opportunitySaved.SavedOpportunityId)).StatusCode);
        await factory.InspectAsync(async db =>
        {
            Assert.Equal(1, await db.SavedOpportunities.CountAsync()); Assert.Equal(2, await db.TradeOpportunities.CountAsync());
            Assert.Equal(2, await db.BusinessNeeds.CountAsync()); Assert.Empty(await db.OpportunityInvitations.ToListAsync());
        });
    }

    [Fact]
    public async Task EffectiveExpiry_HidesOpenOpportunityAndMakesInvitationUnusableWithoutReadWrites()
    {
        var clock = new TestClock(); await using var factory = Factory(clock); await factory.InitializeAsync();
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); await SeedAsync(factory, company, tenant);
        using var admin = Manager(factory, tenant); using var viewer = Business(factory, company);
        var opportunity = await OpenAsync(admin, tenant, Input("INVITED_ONLY") with { ValidUntil = clock.Now.AddHours(1) });
        var invitation = await InviteAsync(admin, tenant, opportunity, company);
        await SaveAsync(viewer, company, "TRADE_OPPORTUNITY", opportunity.TradeOpportunityId);
        clock.Now = clock.Now.AddHours(1);
        factory.Sql.Commands.Clear();
        Assert.Equal(0, (await viewer.GetFromJsonAsync<PagedResult<TradeOpportunityView>>(Route(tenant)))!.TotalCount);
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId)).StatusCode);
        Assert.Equal(0, (await viewer.GetFromJsonAsync<PagedResult<SavedOpportunityView>>(Saved(company)))!.TotalCount);
        Assert.DoesNotContain(factory.Sql.Commands, sql => sql.TrimStart().StartsWith("UPDATE ", StringComparison.OrdinalIgnoreCase) || sql.TrimStart().StartsWith("INSERT ", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.Conflict, (await RespondAsync(viewer, company, invitation, "accept")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await RespondAsync(viewer, company, invitation, "decline")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId + "/invitations", new InviteCompanyInput(company))).StatusCode);
        await factory.InspectAsync(async db =>
        {
            Assert.Equal("OPEN", (await db.TradeOpportunities.SingleAsync()).Status);
            Assert.Equal("PENDING", (await db.OpportunityInvitations.SingleAsync()).Status);
            Assert.Equal(3, await db.Outbox.CountAsync());
        });
    }

    [Fact]
    public void Schema_ExactlyTwelveTablesThreeInternalFksCanonicalUniqueKeysAndNoLaterPhaseEntities()
    {
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);
        var model = db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;
        var entities = model.GetEntityTypes().Where(x => x.ClrType != typeof(BusinessIntroduction) && x.ClrType != typeof(Connection) &&
            x.ClrType != typeof(ConnectionContext) && x.ClrType != typeof(ConnectionHistory)).ToArray();
        Assert.Equal(new[] { "BusinessNeed", "BusinessNeedScope", "CompanyCapabilityProjection", "CompanyIndustryProjection",
            "CompanyMembershipProjection", "CompanySearchProjection", "InboxMessage", "OpportunityInvitation",
            "OutboxMessage", "SavedOpportunity", "TradeOpportunity", "TradeOpportunityRequirement" },
            entities.Select(x => x.GetTableName()!).Order());
        var fks = entities.SelectMany(x => x.GetForeignKeys()).ToArray();
        Assert.Equal(3, fks.Length); Assert.All(fks, x => Assert.Equal(DeleteBehavior.Restrict, x.DeleteBehavior));
        Assert.All(fks, x => Assert.Contains(x.PrincipalEntityType.ClrType, new[] { typeof(BusinessNeed), typeof(TradeOpportunity) }));
        var opportunity = model.FindEntityType(typeof(TradeOpportunity))!;
        Assert.Equal(new[] { "CreatedAt", "CreatedByAccountId", "Description", "ExternalPartyName", "SourceType", "Status",
            "TenantId", "Title", "TradeOpportunityId", "UpdatedAt", "ValidUntil", "Visibility" },
            opportunity.GetProperties().Select(x => x.Name).Order());
        Assert.Null(opportunity.FindProperty("Version")); Assert.Null(opportunity.FindProperty("ValidFrom"));
        Assert.DoesNotContain(opportunity.GetProperties(), x => x.IsConcurrencyToken);
        Assert.Equal(250, opportunity.FindProperty("Title")!.GetMaxLength());
        Assert.Equal(255, opportunity.FindProperty("ExternalPartyName")!.GetMaxLength());
        Assert.Equal(30, opportunity.FindProperty("Visibility")!.GetMaxLength());
        var invitation = model.FindEntityType(typeof(OpportunityInvitation))!;
        Assert.Contains(invitation.GetIndexes(), x => x.IsUnique && x.Properties.Select(p => p.Name).SequenceEqual(new[] { "TradeOpportunityId", "CompanyId" }));
        var saved = model.FindEntityType(typeof(SavedOpportunity))!;
        Assert.Empty(saved.GetForeignKeys());
        Assert.Contains(saved.GetIndexes(), x => x.IsUnique && x.Properties.Select(p => p.Name).SequenceEqual(new[] { "AccountId", "CompanyId", "ObjectType", "ObjectId" }));
        Assert.Equal(false, model.FindEntityType(typeof(TradeOpportunityRequirement))!.FindProperty("IsMandatory")!.GetDefaultValue());
        Assert.Equal(new[] { "BUSINESS_NEED", "TRADE_OPPORTUNITY" }, TradeOpportunityPolicy.SavedObjectTypes.Order());
        Assert.DoesNotContain(model.GetEntityTypes(), x => x.ClrType.Name.Contains("Interest", StringComparison.Ordinal));
        foreach (var type in new[] { typeof(TradeOpportunity), typeof(TradeOpportunityRequirement), typeof(OpportunityInvitation), typeof(SavedOpportunity) })
            foreach (var property in model.FindEntityType(type)!.GetProperties())
            {
                var scalar = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (scalar == typeof(Guid)) Assert.Equal("uuid", property.GetColumnType());
                if (scalar == typeof(DateTimeOffset)) Assert.Equal("timestamp with time zone", property.GetColumnType());
            }
        var migrations = db.GetService<IMigrationsAssembly>();
        Assert.Equal(3, migrations.Migrations.Count(x => !x.Key.EndsWith("_AddIntroductionsAndConnections", StringComparison.Ordinal)));
        var migrationType = Assert.Single(migrations.Migrations, x => x.Key.EndsWith("_AddTradeOpportunities", StringComparison.Ordinal)).Value;
        var migration = migrations.CreateMigration(migrationType, db.Database.ProviderName!);
        var tables = migration.UpOperations.OfType<CreateTableOperation>().ToArray();
        Assert.Equal(4, tables.Length); Assert.Equal(2, tables.Sum(x => x.ForeignKeys.Count));
        Assert.Equal(2, migration.UpOperations.OfType<CreateIndexOperation>().Count(x => x.IsUnique));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Contains("SavedOpportunity", db.GetService<IMigrator>().GenerateScript());
    }

    private static TradeOpportunityInput Input(string visibility = "MEMBERS_ONLY") =>
        new("Opportunity title", "Sanitized public context", "EXTERNAL_BUYER", visibility);
    private static FoundationFactory Factory(TestClock? clock = null) => new(clock ?? new TestClock(), associationTestBoundary: true);
    private static string Route(Guid tenant) => $"/api/tenants/{tenant}/b2b/opportunities";
    private static string Invitations(Guid company) => $"/api/companies/{company}/b2b/opportunity-invitations";
    private static string Saved(Guid company) => $"/api/companies/{company}/b2b/saved-opportunities";
    private static HttpClient Business(FoundationFactory factory, Guid company)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company));
        return client;
    }
    private static HttpClient Manager(FoundationFactory factory, Guid tenant, bool staff = false, bool permission = true)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            FoundationFactory.Token(Guid.NewGuid(), role: staff ? "TEST_ASSOCIATION_STAFF" : "ASSOCIATION_ADMIN", tenantId: tenant, staffPermission: staff && permission));
        return client;
    }
    private static async Task SeedAsync(FoundationFactory factory, Guid company, Guid tenant)
    {
        await factory.SendAsync(FoundationFactory.Company(company)); await factory.SendAsync(FoundationFactory.Membership(tenant, company));
    }
    private static async Task<TradeOpportunityView> CreateAsync(HttpClient client, Guid tenant, TradeOpportunityInput input)
    {
        var response = await client.PostAsJsonAsync(Route(tenant), input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TradeOpportunityView>())!;
    }
    private static async Task<TradeOpportunityView> OpenAsync(HttpClient client, Guid tenant, TradeOpportunityInput input)
    {
        var opportunity = await CreateAsync(client, tenant, input);
        return await ReadAsync<TradeOpportunityView>(await ChangeAsync(client, tenant, opportunity, "open"));
    }
    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, Guid tenant, TradeOpportunityView opportunity, string action) =>
        client.PostAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId + "/" + action, null);
    private static async Task<InvitationView> InviteAsync(HttpClient client, Guid tenant, TradeOpportunityView opportunity, Guid company) =>
        await ReadAsync<InvitationView>(await client.PostAsJsonAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId + "/invitations", new InviteCompanyInput(company)));
    private static Task<HttpResponseMessage> RespondAsync(HttpClient client, Guid company, InvitationView invitation, string response) =>
        client.PostAsync(Invitations(company) + "/" + invitation.OpportunityInvitationId + "/" + response, null);
    private static async Task<SavedOpportunityView> SaveAsync(HttpClient client, Guid company, string type, Guid objectId)
    {
        var response = await client.PostAsJsonAsync(Saved(company), new SavedOpportunityInput(type, objectId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SavedOpportunityView>())!;
    }
    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    private sealed class TestClock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 7, 11, 0, 0, TimeSpan.Zero);
        public DateTimeOffset UtcNow => Now;
    }
}
