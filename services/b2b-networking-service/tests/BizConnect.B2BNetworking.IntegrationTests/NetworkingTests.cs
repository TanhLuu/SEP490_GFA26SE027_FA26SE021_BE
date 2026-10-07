using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.API.Controllers;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Opportunities;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class NetworkingTests
{
    [Fact]
    public async Task AssociationIntroduction_TrustedTenantContextAndAtomicOutboxWithoutConnection()
    {
        await using var f = Factory(); await f.InitializeAsync();
        var tenant = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid();
        await Seed(f, tenant, a, b); using var admin = Manager(f, tenant);
        f.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await admin.PostAsJsonAsync(Assoc(tenant), new IntroductionInput(a, b))).StatusCode);
        f.Sql.FailOutboxWrites = false;
        await f.InspectAsync(async db => Assert.Empty(await db.BusinessIntroductions.ToListAsync()));
        var introduction = await Send(admin, tenant, a, b);
        Assert.Equal("ASSOCIATION", introduction.IntroducerType); Assert.Equal(tenant, introduction.IntroducerId);
        Assert.Equal("SENT", introduction.Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync(Assoc(Guid.NewGuid()), new IntroductionInput(a, b))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Assoc(tenant), new IntroductionInput(a, a))).StatusCode);
        using var owner = Business(f, a);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(Assoc(tenant), new IntroductionInput(a, b))).StatusCode);
        using var staff = Manager(f, tenant, "TEST_ASSOCIATION_STAFF");
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync(Assoc(tenant), new IntroductionInput(a, b))).StatusCode);
        using var permittedStaff = Manager(f, tenant, "TEST_ASSOCIATION_STAFF", true);
        Assert.Equal(HttpStatusCode.Created, (await permittedStaff.PostAsJsonAsync(Assoc(tenant), new IntroductionInput(a, b))).StatusCode);
        await f.InspectAsync(async db =>
        { Assert.Empty(await db.Connections.ToListAsync()); Assert.Equal(2, await db.Outbox.CountAsync()); });
        await using var closed = new FoundationFactory(new Clock()); await closed.InitializeAsync();
        using var prod = Manager(closed, tenant);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await prod.PostAsJsonAsync(Assoc(tenant), new IntroductionInput(a, b))).StatusCode);
    }
    [Fact]
    public async Task BusinessReferral_FeatureIsRequiredAndAllThreeCompaniesMustBeEligible()
    {
        var tenant = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); var introducer = Guid.NewGuid();
        await using var closed = Factory(); await closed.InitializeAsync(); using var disabled = Business(closed, introducer);
        var input = new BusinessIntroductionInput(tenant, a, b);
        var denied = await disabled.PostAsJsonAsync(Intros(introducer), input);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, denied.StatusCode);
        Assert.Contains("MEMBER_REFERRAL_FEATURE_GATE_DEPENDENCY", await denied.Content.ReadAsStringAsync());
        await using var f = Factory(feature: true); await f.InitializeAsync(); await Seed(f, tenant, a, b, introducer);
        using var owner = Business(f, introducer);
        var introduction = await Read<IntroductionView>(await owner.PostAsJsonAsync(Intros(introducer), input), HttpStatusCode.Created);
        Assert.Equal("BUSINESS", introduction.IntroducerType); Assert.Equal(introducer, introduction.IntroducerId);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(Intros(a), input)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(Intros(introducer), input with { TenantId = Guid.NewGuid() })).StatusCode);
        await f.SendAsync(FoundationFactory.Company(b, version: 2, status: "SUSPENDED"));
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(Intros(introducer), input)).StatusCode);
        var mine = await owner.GetFromJsonAsync<PagedResult<IntroductionView>>(Intros(introducer));
        Assert.Equal(1, mine!.TotalCount);
        await f.InspectAsync(async db => Assert.Empty(await db.Connections.ToListAsync()));
    }
    [Fact]
    public async Task IntroductionResponse_OnlyRecipientAndExplicitRequestStartsPending()
    {
        await using var f = Factory(); await f.InitializeAsync();
        var t = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); var stranger = Guid.NewGuid();
        await Seed(f, t, a, b, stranger); using var admin = Manager(f, t); using var from = Business(f, a);
        using var to = Business(f, b); using var other = Business(f, stranger);
        var introduction = await Send(admin, t, a, b);
        Assert.Equal(HttpStatusCode.NotFound, (await from.PostAsync(Intros(a) + "/" + introduction.IntroductionId + "/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Intros(stranger) + "/" + introduction.IntroductionId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Request(from, a, b, t, "INTRODUCTION", introduction.IntroductionId)).StatusCode);
        f.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await to.PostAsync(Intros(b) + "/" + introduction.IntroductionId + "/accept", null)).StatusCode);
        f.Sql.FailOutboxWrites = false;
        var pendingIntroduction = await to.GetFromJsonAsync<IntroductionView>(Intros(b) + "/" + introduction.IntroductionId);
        Assert.Equal("SENT", pendingIntroduction!.Status);
        await Read<IntroductionView>(await to.PostAsync(Intros(b) + "/" + introduction.IntroductionId + "/accept", null));
        await f.InspectAsync(async db => Assert.Empty(await db.Connections.ToListAsync()));
        Assert.Equal(HttpStatusCode.Conflict, (await to.PostAsync(Intros(b) + "/" + introduction.IntroductionId + "/decline", null)).StatusCode);
        var connection = await Read<ConnectionView>(await Request(from, a, b, t, "INTRODUCTION", introduction.IntroductionId));
        Assert.Equal("PENDING", connection.Status);
        var declined = await Send(admin, t, a, b);
        await Read<IntroductionView>(await to.PostAsync(Intros(b) + "/" + declined.IntroductionId + "/decline", null));
        Assert.Equal(HttpStatusCode.NotFound, (await Request(from, a, b, t, "INTRODUCTION", declined.IntroductionId)).StatusCode);
    }
    [Fact]
    public async Task RequestConnection_ParentContextHistoryOutboxRollbackAndReasonAreAtomic()
    {
        await using var f = Factory(); await f.InitializeAsync();
        var t = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); await Seed(f, t, a, b);
        using var from = Business(f, a);
        f.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await Request(from, a, b, t, reason: " Public reason ")).StatusCode);
        f.Sql.FailOutboxWrites = false;
        await f.InspectAsync(async db =>
        {
            Assert.Empty(await db.Connections.ToListAsync()); Assert.Empty(await db.ConnectionContexts.ToListAsync());
            Assert.Empty(await db.ConnectionHistories.ToListAsync()); Assert.Empty(await db.Outbox.ToListAsync());
        });
        var connection = await Read<ConnectionView>(await Request(from, a, b, t, reason: " Public reason "));
        Assert.Equal("PENDING", connection.Status); Assert.Equal(a, connection.RequestedByCompanyId); Assert.Equal(0, connection.Version);
        await f.InspectAsync(async db =>
        {
            var context = await db.ConnectionContexts.SingleAsync(); Assert.Equal(connection.ConnectionId, context.ConnectionId);
            Assert.Equal(t, context.TenantId); Assert.Equal("DIRECT", context.SourceType); Assert.Null(context.SourceRefId);
            var history = await db.ConnectionHistories.SingleAsync(); Assert.Null(history.FromStatus); Assert.Equal("PENDING", history.ToStatus);
            Assert.Equal("Public reason", history.Reason); Assert.NotNull(history.ChangedByAccountId);
            Assert.Equal("PENDING", (await db.Outbox.SingleAsync()).Status);
        });
        var historyPage = await from.GetFromJsonAsync<PagedResult<ConnectionHistoryView>>(Conns(a) + "/" + connection.ConnectionId + "/history");
        Assert.Single(historyPage!.Items);
    }
    [Fact]
    public async Task ReversedDuplicatePair_SelfAndRequesterCannotCreateOrAcceptAgain()
    {
        await using var f = Factory(); await f.InitializeAsync();
        var t = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); await Seed(f, t, a, b);
        using var from = Business(f, a); using var to = Business(f, b);
        var connection = await Read<ConnectionView>(await Request(from, a, b, t));
        Assert.Equal(HttpStatusCode.Conflict, (await Request(to, b, a, t)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Request(from, a, b, t)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Request(from, a, a, t)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Change(from, a, connection, "accept", 0)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Change(from, a, connection, "decline", 0)).StatusCode);
        await f.InspectAsync(async db => Assert.Equal(1, await db.Connections.CountAsync()));
    }
    [Fact]
    public async Task AcceptDecline_VersionHistoryAndOutboxChangeOnlyForRecipient()
    {
        await using var f = Factory(); await f.InitializeAsync();
        var t = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        await Seed(f, t, a, b, c); using var from = Business(f, a); using var to = Business(f, b); using var unrelated = Business(f, c);
        var connection = await Read<ConnectionView>(await Request(from, a, b, t));
        Assert.Equal(HttpStatusCode.NotFound, (await Change(unrelated, c, connection, "accept", 0)).StatusCode);
        f.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await Change(to, b, connection, "accept", 0)).StatusCode);
        f.Sql.FailOutboxWrites = false;
        var connected = await Read<ConnectionView>(await Change(to, b, connection, "accept", 0));
        Assert.Equal("CONNECTED", connected.Status); Assert.Equal(1, connected.Version); Assert.NotNull(connected.ConnectedAt);
        var second = await Read<ConnectionView>(await Request(from, a, c, t));
        var declined = await Read<ConnectionView>(await Change(unrelated, c, second, "decline", 0));
        Assert.Equal("DECLINED", declined.Status); Assert.Equal(1, declined.Version); Assert.Null(declined.ConnectedAt);
        await f.InspectAsync(async db =>
        { Assert.Equal(4, await db.ConnectionHistories.CountAsync()); Assert.Equal(4, await db.Outbox.CountAsync()); });
    }
    [Fact]
    public async Task CloseBlock_StaleVersionTerminalReopenAndNoDelete()
    {
        await using var f = Factory(); await f.InitializeAsync();
        var t = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        await Seed(f, t, a, b, c); using var from = Business(f, a); using var to = Business(f, b);
        var connection = await Read<ConnectionView>(await Request(from, a, b, t));
        Assert.Equal(HttpStatusCode.Conflict, (await Change(from, a, connection, "close", 0)).StatusCode);
        connection = await Read<ConnectionView>(await Change(to, b, connection, "accept", 0));
        Assert.Equal(HttpStatusCode.Conflict, (await Change(from, a, connection, "close", 0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await from.PostAsJsonAsync(Conns(a) + "/" + connection.ConnectionId + "/close", new { reason = "missing version" })).StatusCode);
        connection = await Read<ConnectionView>(await Change(from, a, connection, "close", 1));
        Assert.Equal("CLOSED", connection.Status); Assert.Equal(2, connection.Version); Assert.NotNull(connection.ClosedAt);
        Assert.Equal(HttpStatusCode.Conflict, (await Request(to, b, a, t)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await from.DeleteAsync(Conns(a) + "/" + connection.ConnectionId)).StatusCode);
        var pending = await Read<ConnectionView>(await Request(from, a, c, t));
        var blocked = await Read<ConnectionView>(await Change(from, a, pending, "block", 0));
        Assert.Equal("BLOCKED", blocked.Status); Assert.Equal(1, blocked.Version);
        Assert.Equal(HttpStatusCode.Conflict, (await Request(from, a, c, t)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Change(from, a, blocked, "block", 1)).StatusCode);
        await f.InspectAsync(async db => { Assert.Equal(2, await db.Connections.CountAsync()); Assert.Equal(5, await db.ConnectionHistories.CountAsync()); });
    }
    [Fact]
    public async Task MultipleContexts_ConnectedPairAddsOnlyNewProvenanceAndHistoryIsPrivatePagedReadOnly()
    {
        await using var f = Factory(); await f.InitializeAsync();
        var t = Guid.NewGuid(); var t2 = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        await Seed(f, t, a, b, c); await f.SendAsync(FoundationFactory.Membership(t2, a)); await f.SendAsync(FoundationFactory.Membership(t2, b));
        using var from = Business(f, a); using var to = Business(f, b); using var other = Business(f, c);
        var connection = await Read<ConnectionView>(await Request(from, a, b, t));
        connection = await Read<ConnectionView>(await Change(to, b, connection, "accept", 0));
        var reused = await Read<ConnectionView>(await Request(to, b, a, t2));
        Assert.Equal(connection, reused);
        await Read<ConnectionView>(await Request(from, a, b, t2)); await Read<ConnectionView>(await Request(to, b, a, t));
        await f.InspectAsync(async db =>
        {
            Assert.Equal(1, await db.Connections.CountAsync()); Assert.Equal(2, await db.ConnectionContexts.CountAsync());
            Assert.Equal(2, await db.ConnectionHistories.CountAsync()); Assert.Equal(2, await db.Outbox.CountAsync());
        });
        f.Sql.Commands.Clear();
        var detail = await from.GetFromJsonAsync<ConnectionDetailView>(Conns(a) + "/" + connection.ConnectionId + "?contextPageSize=1");
        Assert.Equal(2, detail!.Contexts.TotalCount); Assert.Single(detail.Contexts.Items);
        var history = await from.GetFromJsonAsync<PagedResult<ConnectionHistoryView>>(Conns(a) + "/" + connection.ConnectionId + "/history?pageSize=1");
        Assert.Equal(2, history!.TotalCount); Assert.Single(history.Items);
        var interactions = await from.GetFromJsonAsync<PagedResult<InteractionView>>(Interactions(a) + "?pageSize=2");
        Assert.Equal(4, interactions!.TotalCount); Assert.Equal(2, interactions.Items.Count);
        Assert.Contains(f.Sql.Commands, sql => sql.Contains("LIMIT", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(f.Sql.Commands, sql => sql.TrimStart().StartsWith("UPDATE ", StringComparison.OrdinalIgnoreCase) || sql.TrimStart().StartsWith("INSERT ", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Conns(c) + "/" + connection.ConnectionId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Conns(c) + "/" + connection.ConnectionId + "/history")).StatusCode);
        Assert.Equal(0, (await other.GetFromJsonAsync<PagedResult<InteractionView>>(Interactions(c)))!.TotalCount);
        Assert.Equal(HttpStatusCode.Forbidden, (await to.GetAsync(Conns(a))).StatusCode);
    }
    [Fact]
    public async Task ContextVisibility_NeedOpportunityAndUnavailableEventNeverWidenTenantOrPrivateData()
    {
        await using var f = Factory(); await f.InitializeAsync();
        var t = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        await Seed(f, t, a, b); await f.SendAsync(FoundationFactory.Company(c));
        using var from = Business(f, a); using var to = Business(f, b); using var admin = Manager(f, t);
        Assert.Equal(HttpStatusCode.Forbidden, (await Request(from, a, c, t)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Request(from, a, b, Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Request(from, a, b, t, "BUSINESS_NEED", Guid.NewGuid())).StatusCode);
        var need = await Read<BusinessNeedView>(await to.PostAsJsonAsync($"/api/companies/{b}/b2b/needs",
            new BusinessNeedInput("Need", "Description", "BUY", "ASSOCIATION_SCOPED", null, null, [t])), HttpStatusCode.Created);
        need = await Read<BusinessNeedView>(await to.PostAsJsonAsync($"/api/companies/{b}/b2b/needs/{need.BusinessNeedId}/activate",
            new BusinessNeedVersionInput(0)));
        await Read<ConnectionView>(await Request(from, a, b, t, "BUSINESS_NEED", need.BusinessNeedId));
        Assert.Equal(HttpStatusCode.NotFound, (await Request(to, b, a, t, "BUSINESS_NEED", need.BusinessNeedId)).StatusCode);
        var opportunity = await Read<TradeOpportunityView>(await admin.PostAsJsonAsync($"/api/tenants/{t}/b2b/opportunities",
            new TradeOpportunityInput("Opportunity", "Description", "OTHER", "INVITED_ONLY")), HttpStatusCode.Created);
        opportunity = await Read<TradeOpportunityView>(await admin.PostAsync($"/api/tenants/{t}/b2b/opportunities/{opportunity.TradeOpportunityId}/open", null));
        Assert.Equal(HttpStatusCode.NotFound, (await Request(from, a, b, t, "TRADE_OPPORTUNITY", opportunity.TradeOpportunityId)).StatusCode);
        var privateNeed = await Read<BusinessNeedView>(await to.PostAsJsonAsync($"/api/companies/{b}/b2b/needs",
            new BusinessNeedInput("Private", "Private description", "BUY", "PRIVATE")), HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.NotFound, (await Request(from, a, b, t, "BUSINESS_NEED", privateNeed.BusinessNeedId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync(Assoc(t), new IntroductionInput(a, b,
            BusinessNeedId: privateNeed.BusinessNeedId))).StatusCode);
        await Read<InvitationView>(await admin.PostAsJsonAsync($"/api/tenants/{t}/b2b/opportunities/{opportunity.TradeOpportunityId}/invitations", new InviteCompanyInput(a)));
        await Read<InvitationView>(await admin.PostAsJsonAsync($"/api/tenants/{t}/b2b/opportunities/{opportunity.TradeOpportunityId}/invitations", new InviteCompanyInput(b)));
        var contextualIntroduction = await SendCore(admin, t, new IntroductionInput(a, b, need.BusinessNeedId, opportunity.TradeOpportunityId));
        Assert.Equal(need.BusinessNeedId, contextualIntroduction.BusinessNeedId);
        Assert.Equal(opportunity.TradeOpportunityId, contextualIntroduction.TradeOpportunityId);
        await f.SendAsync(FoundationFactory.Membership(t, c));
        var opportunityConnection = await Read<ConnectionView>(await Request(from, a, c, t, "TRADE_OPPORTUNITY", opportunity.TradeOpportunityId));
        Assert.Equal("PENDING", opportunityConnection.Status);
        await admin.PostAsync($"/api/tenants/{t}/b2b/opportunities/{opportunity.TradeOpportunityId}/close", null);
        Assert.Equal(HttpStatusCode.NotFound, (await Request(from, a, c, t, "TRADE_OPPORTUNITY", opportunity.TradeOpportunityId)).StatusCode);
        var eventDenied = await Request(from, a, b, t, "EVENT", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, eventDenied.StatusCode);
        Assert.Contains("EVENT_CONNECTION_CONTEXT_VERIFICATION_DEFERRED", await eventDenied.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await Request(from, a, b, t, "AI", Guid.NewGuid())).StatusCode);
        await using var eventFake = Factory(events: true); await eventFake.InitializeAsync();
        await eventFake.SendAsync(FoundationFactory.Company(a)); await eventFake.SendAsync(FoundationFactory.Company(c));
        using var eventCaller = Business(eventFake, a);
        Assert.Equal(HttpStatusCode.Forbidden, (await Request(eventCaller, a, c, t)).StatusCode);
        var eventConnection = await Read<ConnectionView>(await Request(eventCaller, a, c, t, "EVENT", Guid.NewGuid()));
        Assert.Equal("PENDING", eventConnection.Status);
    }
    [Fact]
    public void Schema_SixteenTablesSevenRestrictedInternalFksCanonicalColumnsIndexesAndNoFutureTables()
    {
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);
        var model = db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;
        var names = model.GetEntityTypes().Select(x => x.GetTableName()!).Order().ToArray();
        Assert.Equal(new[] { "BusinessIntroduction", "BusinessNeed", "BusinessNeedScope", "CompanyCapabilityProjection",
            "CompanyIndustryProjection", "CompanyMembershipProjection", "CompanySearchProjection", "Connection", "ConnectionContext",
            "ConnectionHistory", "InboxMessage", "OpportunityInvitation", "OutboxMessage", "SavedOpportunity", "TradeOpportunity", "TradeOpportunityRequirement" }, names);
        var fks = model.GetEntityTypes().SelectMany(x => x.GetForeignKeys()).ToArray();
        Assert.Equal(7, fks.Length); Assert.All(fks, x => Assert.Equal(DeleteBehavior.Restrict, x.DeleteBehavior));
        Assert.All(fks, x => Assert.Contains(x.PrincipalEntityType.ClrType, new[] { typeof(BusinessNeed), typeof(TradeOpportunity), typeof(Connection) }));
        var connection = model.FindEntityType(typeof(Connection))!;
        Assert.Empty(connection.GetForeignKeys());
        Assert.Equal(new[] { "ClosedAt", "CompanyAId", "CompanyBId", "ConnectedAt", "ConnectionId", "RequestedAt", "RequestedByCompanyId", "Status", "Version" },
            connection.GetProperties().Select(x => x.Name).Order());
        Assert.Contains(connection.GetIndexes(), x => x.IsUnique && x.Properties.Select(p => p.Name).SequenceEqual(new[] { "CompanyAId", "CompanyBId" }));
        Assert.Contains(connection.GetIndexes(), x => x.Properties.Select(p => p.Name).SequenceEqual(new[] { "Status" }));
        Assert.True(connection.FindProperty("Version")!.IsConcurrencyToken); Assert.Equal(0L, connection.FindProperty("Version")!.GetDefaultValue());
        var intro = model.FindEntityType(typeof(BusinessIntroduction))!;
        Assert.Equal(new[] { "BusinessNeedId", "CreatedAt", "FromCompanyId", "IntroducerId", "IntroducerType", "IntroductionId", "Message", "Status", "ToCompanyId", "TradeOpportunityId" },
            intro.GetProperties().Select(x => x.Name).Order());
        Assert.Equal(2, intro.GetForeignKeys().Count()); Assert.All(intro.GetForeignKeys(), x => Assert.False(x.IsRequired));
        var context = model.FindEntityType(typeof(ConnectionContext))!;
        Assert.Equal(6, context.GetProperties().Count()); Assert.DoesNotContain(context.GetIndexes(), x => x.IsUnique);
        Assert.Equal(7, model.FindEntityType(typeof(ConnectionHistory))!.GetProperties().Count());
        Assert.Contains(model.FindEntityType(typeof(ConnectionHistory))!.GetIndexes(), x => x.Properties.Select(p => p.Name).SequenceEqual(new[] { "ConnectionId", "OccurredAt" }));
        foreach (var type in new[] { typeof(BusinessIntroduction), typeof(Connection), typeof(ConnectionContext), typeof(ConnectionHistory) })
            foreach (var p in model.FindEntityType(type)!.GetProperties())
            {
                var scalar = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
                if (scalar == typeof(Guid)) Assert.Equal("uuid", p.GetColumnType());
                if (scalar == typeof(DateTimeOffset)) Assert.Equal("timestamp with time zone", p.GetColumnType());
            }
        Assert.Equal(new[] { "BUSINESS_NEED", "DIRECT", "EVENT", "INTRODUCTION", "TRADE_OPPORTUNITY" }, NetworkingPolicy.SourceTypes.Order());
        var migrations = db.GetService<IMigrationsAssembly>(); Assert.Equal(4, migrations.Migrations.Count);
        var migration = migrations.CreateMigration(Assert.Single(migrations.Migrations, x => x.Key.EndsWith("_AddIntroductionsAndConnections", StringComparison.Ordinal)).Value, db.Database.ProviderName!);
        var tables = migration.UpOperations.OfType<CreateTableOperation>().ToArray();
        Assert.Equal(4, tables.Length); Assert.Equal(4, tables.Sum(x => x.ForeignKeys.Count));
        Assert.Single(migration.UpOperations.OfType<CreateIndexOperation>(), x => x.IsUnique);
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Contains("ConnectionHistory", db.GetService<IMigrator>().GenerateScript());
    }
    private static FoundationFactory Factory(bool feature = false, bool events = false) => new(new Clock(), true, feature, events);
    private static async Task Seed(FoundationFactory f, Guid tenant, params Guid[] companies)
    { foreach (var c in companies) { await f.SendAsync(FoundationFactory.Company(c)); await f.SendAsync(FoundationFactory.Membership(tenant, c)); } }
    private static HttpClient Business(FoundationFactory f, Guid company)
    { var client = f.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company)); return client; }
    private static HttpClient Manager(FoundationFactory f, Guid tenant, string role = "ASSOCIATION_ADMIN", bool permission = false)
    { var client = f.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(Guid.NewGuid(), role: role, tenantId: tenant, staffPermission: permission)); return client; }
    private static string Assoc(Guid t) => $"/api/tenants/{t}/b2b/introductions";
    private static string Intros(Guid c) => $"/api/companies/{c}/b2b/introductions";
    private static string Conns(Guid c) => $"/api/companies/{c}/b2b/connections";
    private static string Interactions(Guid c) => $"/api/companies/{c}/b2b/interactions";
    private static Task<IntroductionView> Send(HttpClient admin, Guid tenant, Guid a, Guid b) =>
        SendCore(admin, tenant, new IntroductionInput(a, b, Message: " Public message "));
    private static async Task<IntroductionView> SendCore(HttpClient admin, Guid tenant, IntroductionInput input) =>
        await Read<IntroductionView>(await admin.PostAsJsonAsync(Assoc(tenant), input), HttpStatusCode.Created);
    private static Task<HttpResponseMessage> Request(HttpClient client, Guid from, Guid target, Guid tenant,
        string source = "DIRECT", Guid? reference = null, string? reason = null) =>
        client.PostAsJsonAsync(Conns(from), new ConnectionRequestInput(target, tenant, source, reference, reason));
    private static Task<HttpResponseMessage> Change(HttpClient client, Guid company, ConnectionView c, string action, long version) =>
        client.PostAsJsonAsync(Conns(company) + "/" + c.ConnectionId + "/" + action, new ConnectionTransitionInput(version, " Human reason "));
    private static async Task<T> Read<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    { Assert.Equal(expected, response.StatusCode); return (await response.Content.ReadFromJsonAsync<T>())!; }
    private sealed class Clock : IClock
    { public DateTimeOffset UtcNow => new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero); }
}
