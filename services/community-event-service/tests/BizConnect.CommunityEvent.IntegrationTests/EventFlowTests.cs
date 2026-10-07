using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MediatR;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceCreated;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceRejected;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentFailed;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class EventFlowTests
{
    private static string Route(ContentTestHost h) => $"/api/tenants/{h.Tenant}/events";
    private static EventConfiguration Config(bool paid = false, int? capacity = null, string visibility = "PUBLIC") =>
        new("Conference", DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(1).AddHours(2), visibility, paid, capacity);
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    private static async Task<EventDto> Create(ContentTestHost h, HttpClient admin, EventConfiguration? config = null) =>
        await Read<EventDto>(await admin.PostAsJsonAsync(Route(h), config ?? Config()));
    private static async Task<EventDto> Transition(ContentTestHost h, HttpClient admin, EventDto e, string op) =>
        await Read<EventDto>(await admin.PostAsJsonAsync($"{Route(h)}/{e.EventId}/{op}", new EventVersionRequest(e.Version)));
    private static async Task<EventDto> Open(ContentTestHost h, HttpClient admin, EventConfiguration? config = null)
    {
        var e = await Create(h, admin, config); e = await Transition(h, admin, e, "publish"); return await Transition(h, admin, e, "open");
    }
    private static Task<HttpResponseMessage> Register(ContentTestHost h, HttpClient client, EventDto e) => client.PostAsync($"{Route(h)}/{e.EventId}/registrations", null);
    private static Func<Task> Rendezvous()
    {
        var count = 0; var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return async () => { if (Interlocked.Increment(ref count) == 2) ready.TrySetResult(); await ready.Task.WaitAsync(TimeSpan.FromSeconds(20)); };
    }
    private static EventFeeNotice Notice(ContentTestHost h, EventRegistrationDto r, Guid? invoice, string kind = "EventFeeInvoiceCreated") =>
        new(Guid.NewGuid(), kind, 1, h.Tenant, r.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice, DateTimeOffset.UtcNow);
    private static async Task Handle(ContentTestHost h, EventFeeNotice notice)
    {
        await using var scope = h.Services.CreateAsyncScope();
        IRequest command = notice.Kind switch
        {
            "EventFeeInvoiceCreated" => new HandleEventFeeInvoiceCreatedCommand(notice),
            "EventFeePaymentVerified" => new HandleEventFeePaymentVerifiedCommand(notice),
            "EventFeeInvoiceRejected" => new HandleEventFeeInvoiceRejectedCommand(notice),
            "EventFeePaymentFailed" => new HandleEventFeePaymentFailedCommand(notice),
            _ => throw new ArgumentException("Unsupported Billing notice.")
        };
        await scope.ServiceProvider.GetRequiredService<ISender>().Send(command);
    }
    private static async Task<EventRegistrationDto> Mine(ContentTestHost h, HttpClient client, EventDto e) =>
        await Read<EventRegistrationDto>(await client.GetAsync($"{Route(h)}/{e.EventId}/registrations/me"));

    [Fact]
    public async Task CreateUpdatePublishTrustActorAndEnforceApiAndDatabaseVersions()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync();
        var config = Config(); var body = JsonSerializer.SerializeToNode(config, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        body["createdByAccountId"] = Guid.NewGuid(); body["tenantId"] = Guid.NewGuid(); body["version"] = 999; body["status"] = "OPEN";
        var e = await Read<EventDto>(await admin.PostAsJsonAsync(Route(h), body));
        Assert.Equal(h.Account, e.CreatedByAccountId); Assert.Equal(h.Tenant, e.TenantId); Assert.Equal("DRAFT", e.Status); Assert.Equal(1, e.Version);
        var path = $"{Route(h)}/{e.EventId}";
        var updated = await Read<EventDto>(await admin.PutAsJsonAsync(path, new EventUpdateRequest(e.Version, config with { Title = "Updated" })));
        Assert.Equal(2, updated.Version);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(path + "/publish", new EventVersionRequest(e.Version))).StatusCode);
        var published = await Transition(h, admin, updated, "publish"); Assert.Equal(3, published.Version);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(path, new EventUpdateRequest(published.Version, config))).StatusCode);
        foreach (var denied in new[] { h.Client("BUSINESS_OWNER"), h.Client(tenant: Guid.NewGuid()), h.Client("CUSTOM", scope: "UNIT", eventPermissions: true) })
        {
            using (denied) Assert.Equal(HttpStatusCode.Forbidden, (await denied.PostAsJsonAsync(Route(h), config)).StatusCode);
        }
        using var staff = h.Client("CUSTOM", scope: "TENANT", eventPermissions: true);
        await Create(h, staff);
        // Exercise EF's own token, not just the API supplied-version check.
        var draft = await Create(h, admin);
        await using var first = h.NewDb(); await using var second = h.NewDb();
        var a = await first.Events.SingleAsync(x => x.EventId == draft.EventId);
        var b = await second.Events.SingleAsync(x => x.EventId == draft.EventId);
        a.Update(config with { Title = "Winner" }, DateTimeOffset.UtcNow); await first.SaveChangesAsync();
        b.Update(config with { Title = "Stale" }, DateTimeOffset.UtcNow);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task ScheduleRoundtripSortAndInvalidReplacementRollBack()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync();
        var c = Config(); c = c with { Schedule = [new("Second", c.StartsAt.AddHours(1), c.EndsAt, 2), new("First", c.StartsAt, c.StartsAt.AddHours(1), 1)] };
        var e = await Create(h, admin, c); var path = $"{Route(h)}/{e.EventId}";
        Assert.Equal(new[] { "First", "Second" }, e.Schedule.Select(i => i.Title));
        var invalid = c with { Schedule = [new("Outside", c.StartsAt.AddHours(-1), c.EndsAt)] };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(path, new EventUpdateRequest(e.Version, invalid))).StatusCode);
        var unchanged = await Read<EventDto>(await admin.GetAsync(path)); Assert.Equal(e.Version, unchanged.Version); Assert.Equal(2, unchanged.Schedule.Count);
        var replaced = await Read<EventDto>(await admin.PutAsJsonAsync(path, new EventUpdateRequest(e.Version, c with { Schedule = [new("Full", c.StartsAt, c.EndsAt)] })));
        await using var db = h.NewDb(); Assert.Single(await db.EventScheduleItems.ToListAsync());
        var published = await Transition(h, admin, replaced, "publish");
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(path, new EventUpdateRequest(published.Version, c))).StatusCode);
    }

    [Fact]
    public async Task PublicRegistrationRequiresActiveCompanyAndIgnoresBodyIdentityOrPaymentFlags()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var e = await Open(h, admin); var path = $"{Route(h)}/{e.EventId}";
        using var anonymous = h.CreateClient(); Assert.Equal(HttpStatusCode.Unauthorized, (await Register(h, anonymous, e)).StatusCode);
        h.EventBoundary.CompanyUsable = false; Assert.Equal(HttpStatusCode.Forbidden, (await Register(h, owner, e)).StatusCode);
        h.EventBoundary.CompanyUsable = true; h.EventBoundary.Unavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Register(h, owner, e)).StatusCode);
        h.EventBoundary.Unavailable = false; h.EventBoundary.WrongContext = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Register(h, owner, e)).StatusCode); h.EventBoundary.WrongContext = false;
        var r = await Read<EventRegistrationDto>(await owner.PostAsJsonAsync(path + "/registrations", new { accountId = Guid.NewGuid(), companyId = Guid.NewGuid(), status = "PENDING_PAYMENT", paid = true }));
        Assert.Equal(h.Account, r.AccountId); Assert.Equal(h.Company, r.CompanyId); Assert.Null(r.MembershipId); Assert.Null(r.BillingInvoiceId); Assert.Equal("CONFIRMED", r.Status);
        Assert.Equal(0, h.EventBoundary.FeeCalls);
        using var other = h.Client("BUSINESS_OWNER", account: Guid.NewGuid());
        using var otherCompany = h.Client("BUSINESS_OWNER", company: Guid.NewGuid());
        foreach (var client in new[] { other, otherCompany }) Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path + "/registrations/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(path + "/registrations")).StatusCode);
        var page = await Read<PageResult<EventRegistrationDto>>(await admin.GetAsync(path + "/registrations?status=CONFIRMED&pageSize=1")); Assert.Equal(1, page.TotalCount);
        var draft = await Create(h, admin); Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{Route(h)}/{draft.EventId}")).StatusCode);
        var available = await Read<PageResult<EventSummary>>(await owner.GetAsync(Route(h) + "/available?pageSize=1")); Assert.Equal(1, available.TotalCount);
        Assert.Equal(e.EventId, available.Items.Single().EventId);
        await using var db = h.NewDb(); Assert.Empty(await db.OutboxMessages.ToListAsync());
    }

    [Fact]
    public async Task MembersOnlyRequiresAuthoritativeMembershipAndTargetedCannotPublish()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var e = await Open(h, admin, Config(visibility: "MEMBERS_ONLY"));
        Assert.Equal(HttpStatusCode.Forbidden, (await Register(h, owner, e)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync($"{Route(h)}/{e.EventId}")).StatusCode);
        Assert.Empty((await Read<PageResult<EventSummary>>(await owner.GetAsync(Route(h) + "/available"))).Items);
        h.EventBoundary.MemberActive = true;
        var r = await Read<EventRegistrationDto>(await Register(h, owner, e)); Assert.Equal(h.EventBoundary.Membership, r.MembershipId);
        var targeted = await Create(h, admin, Config(visibility: "TARGETED"));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"{Route(h)}/{targeted.EventId}/publish", new EventVersionRequest(targeted.Version))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Register(h, owner, targeted)).StatusCode);
        await using var production = new ContentTestHost(); using var prodAdmin = await production.InitializeAsync(); using var prodOwner = production.Client("BUSINESS_OWNER");
        var free = await Open(production, prodAdmin);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Register(production, prodOwner, free)).StatusCode);
    }

    [Fact]
    public async Task DuplicateConcurrentRegistrationHasOneWinnerAndDatabaseUniqueGuard()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var e = await Open(h, admin); h.EventBoundary.BeforeResolve = Rendezvous();
        var results = await Task.WhenAll(Register(h, owner, e), Register(h, owner, e));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK); Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        h.EventBoundary.BeforeResolve = null; Assert.Equal(HttpStatusCode.Conflict, (await Register(h, owner, e)).StatusCode);
        await using var db = h.NewDb(); Assert.Single(await db.EventRegistrations.ToListAsync());
        var entity = await db.Events.SingleAsync();
        db.EventRegistrations.Add(EventRegistration.Create(entity, h.Account, h.Company, null, 1, DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ConcurrentCapacityOneReservesPendingSeatsAndWaitlistsWithoutInvoice()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync();
        using var first = h.Client("BUSINESS_OWNER"); using var second = h.Client("BUSINESS_OWNER", account: Guid.NewGuid());
        foreach (var paid in new[] { false, true })
        {
            var e = await Open(h, admin, Config(paid, 1)); h.EventBoundary.BeforeResolve = Rendezvous();
            var responses = await Task.WhenAll(Register(h, first, e), Register(h, second, e)); h.EventBoundary.BeforeResolve = null;
            var registrations = await Task.WhenAll(responses.Select(Read<EventRegistrationDto>));
            Assert.Single(registrations, r => r.Status == (paid ? "PENDING_PAYMENT" : "CONFIRMED"));
            Assert.Single(registrations, r => r.Status == "WAITLISTED");
            await using var db = h.NewDb();
            Assert.Equal(1, await db.EventRegistrations.CountAsync(r => r.EventId == e.EventId && (r.Status == "PENDING_PAYMENT" || r.Status == "CONFIRMED")));
            if (paid) Assert.Single(await db.OutboxMessages.ToListAsync()); else Assert.Empty(await db.OutboxMessages.ToListAsync());
        }
    }

    [Fact]
    public async Task PaidRegistrationAndSingleStableInvoiceRequestCommitOrRollbackTogether()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var draft = await Create(h, admin, Config(true)); var path = $"{Route(h)}/{draft.EventId}";
        h.EventBoundary.FeeUnavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.PostAsJsonAsync(path + "/publish", new EventVersionRequest(draft.Version))).StatusCode);
        h.EventBoundary.FeeUnavailable = false; h.EventBoundary.FeeValid = false;
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(path + "/publish", new EventVersionRequest(draft.Version))).StatusCode);
        h.EventBoundary.FeeValid = true; var e = await Transition(h, admin, await Transition(h, admin, draft, "publish"), "open");
        h.Sql.FailAfterOutboxInsert = true; Assert.Equal(HttpStatusCode.InternalServerError, (await Register(h, owner, e)).StatusCode);
        h.Sql.FailAfterOutboxInsert = false;
        await using (var db = h.NewDb()) { Assert.Empty(await db.EventRegistrations.ToListAsync()); Assert.Empty(await db.OutboxMessages.ToListAsync()); }
        var r = await Read<EventRegistrationDto>(await owner.PostAsJsonAsync(path + "/registrations", new { paid = true, billingInvoiceId = Guid.NewGuid(), status = "CONFIRMED" }));
        Assert.Equal("PENDING_PAYMENT", r.Status); Assert.Null(r.BillingInvoiceId);
        Assert.Equal(HttpStatusCode.Conflict, (await Register(h, owner, e)).StatusCode);
        await using var verify = h.NewDb(); var message = await verify.OutboxMessages.SingleAsync();
        Assert.Equal("EventFeeInvoiceRequested", message.EventType); Assert.Equal("PENDING", message.Status);
        using var payload = JsonDocument.Parse(message.Payload);
        Assert.Equal(r.RegistrationId, payload.RootElement.GetProperty("IdempotencyKey").GetGuid());
        Assert.Equal(e.EventId, payload.RootElement.GetProperty("EventId").GetGuid());
        Assert.DoesNotContain(payload.RootElement.EnumerateObject(), p => p.Name is "Amount" or "Currency");
    }

    [Fact]
    public async Task BillingInboxSeparatesInvoiceFromVerifiedPaymentAndAppliesIdempotently()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var e = await Open(h, admin, Config(true, 1)); var r = await Read<EventRegistrationDto>(await Register(h, owner, e)); var invoice = Guid.NewGuid();
        var created = Notice(h, r, invoice); var verified = Notice(h, r, invoice, "EventFeePaymentVerified");
        await Assert.ThrowsAsync<ConflictException>(() => Handle(h, verified));
        await Handle(h, Notice(h, r, null, "EventFeeInvoiceRejected")); Assert.Equal("PENDING_PAYMENT", (await Mine(h, owner, e)).Status);
        await Assert.ThrowsAsync<ConflictException>(() => Handle(h, created with { CompanyId = Guid.NewGuid() }));
        await Handle(h, created);
        // jsonb may reorder keys/whitespace; delivery identity compares structured payload values.
        await using (var canonicalize = h.NewDb())
        {
            var fields = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(created))!;
            var normalized = JsonSerializer.Serialize(fields.OrderByDescending(p => p.Key).ToDictionary(p => p.Key, p => p.Value));
            await canonicalize.InboxMessages.Where(m => m.EventId == created.IntegrationEventId).ExecuteUpdateAsync(s => s.SetProperty(m => m.Payload, normalized));
        }
        await Handle(h, created);
        var invoiced = await Mine(h, owner, e); Assert.Equal("PENDING_PAYMENT", invoiced.Status); Assert.Equal(invoice, invoiced.BillingInvoiceId); Assert.Equal(2, invoiced.Version);
        await Handle(h, created with { IntegrationEventId = Guid.NewGuid() }); Assert.Equal(2, (await Mine(h, owner, e)).Version);
        await Handle(h, Notice(h, r, invoice, "EventFeePaymentFailed")); Assert.Equal("PENDING_PAYMENT", (await Mine(h, owner, e)).Status);
        h.Sql.FailAfterInsertTable = "inbox_messages";
        await Assert.ThrowsAsync<DbUpdateException>(() => Handle(h, verified)); h.Sql.FailAfterInsertTable = null;
        Assert.Equal("PENDING_PAYMENT", (await Mine(h, owner, e)).Status);
        await using (var check = h.NewDb()) Assert.False(await check.InboxMessages.AnyAsync(m => m.EventId == verified.IntegrationEventId));
        await Handle(h, verified); await Handle(h, verified); await Handle(h, verified with { IntegrationEventId = Guid.NewGuid() });
        var confirmed = await Mine(h, owner, e); Assert.Equal("CONFIRMED", confirmed.Status); Assert.Equal(3, confirmed.Version);
        await Assert.ThrowsAsync<ConflictException>(() => Handle(h, verified with { BillingInvoiceId = Guid.NewGuid() }));
        await using var db = h.NewDb(); Assert.Single(await db.EventRegistrations.ToListAsync());
        Assert.All(await db.InboxMessages.ToListAsync(), m => Assert.Equal("PROCESSED", m.Status));
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsync($"{Route(h)}/{e.EventId}/mark-paid", null)).StatusCode);
    }

    [Fact]
    public async Task CancellationRetainsRowsRejectsStaleVersionAndNeverRefundsOrPromotes()
    {
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        using var waiter = h.Client("BUSINESS_OWNER", account: Guid.NewGuid());
        foreach (var paid in new[] { false, true })
        {
            var e = await Open(h, admin, Config(paid, 1)); var r = await Read<EventRegistrationDto>(await Register(h, owner, e));
            await Read<EventRegistrationDto>(await Register(h, waiter, e));
            Guid? invoice = null;
            if (paid)
            {
                invoice = Guid.NewGuid(); await Handle(h, Notice(h, r, invoice)); await Handle(h, Notice(h, r, invoice, "EventFeePaymentVerified"));
            }
            var current = await Mine(h, owner, e); var path = $"{Route(h)}/{e.EventId}/registrations/me/cancel";
            Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path, new EventVersionRequest(current.Version + 1))).StatusCode);
            var cancelled = await Read<EventRegistrationDto>(await owner.PostAsJsonAsync(path, new EventVersionRequest(current.Version)));
            Assert.Equal("CANCELLED", cancelled.Status); Assert.NotNull(cancelled.CancelledAt); Assert.Equal(current.Version + 1, cancelled.Version);
            Assert.Equal(invoice, cancelled.BillingInvoiceId);
            Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path, new EventVersionRequest(current.Version))).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await Register(h, owner, e)).StatusCode);
            Assert.Equal("WAITLISTED", (await Mine(h, waiter, e)).Status);
            var cancelledEvent = await Transition(h, admin, e, "cancel"); Assert.Equal("CANCELLED", cancelledEvent.Status);
            if (paid) await Handle(h, Notice(h, r, invoice, "EventFeePaymentVerified"));
            Assert.Equal("CANCELLED", (await Mine(h, owner, e)).Status);
        }
        await using var db = h.NewDb(); Assert.Equal(4, await db.EventRegistrations.CountAsync());
        Assert.All(await db.OutboxMessages.ToListAsync(), m => Assert.Equal("EventFeeInvoiceRequested", m.EventType));
        Assert.Single(await db.OutboxMessages.ToListAsync());
    }

    [Fact]
    public async Task SchemaMigrationAndOpenApiHaveThreeNewTablesAndTwoInternalForeignKeys()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        var entities = db.Model.GetEntityTypes().Where(e => e.ClrType.Namespace != "BizConnect.CommunityEvent.Domain.CheckIn").ToArray(); Assert.Equal(21, entities.Length); Assert.Equal(18, entities.Sum(e => e.GetForeignKeys().Count()));
        var events = entities.Where(e => e.ClrType.Namespace == typeof(Event).Namespace).ToArray(); Assert.Equal(3, events.Length);
        Assert.Equal(2, events.Sum(e => e.GetForeignKeys().Count()));
        Assert.All(entities.SelectMany(e => e.GetForeignKeys()), fk => Assert.Contains(fk.PrincipalEntityType, entities));
        foreach (var type in new[] { typeof(Event), typeof(EventRegistration) }) Assert.True(db.Model.FindEntityType(type)!.FindProperty("Version")!.IsConcurrencyToken);
        Assert.Equal(19, db.Model.FindEntityType(typeof(Event))!.GetProperties().Count());
        Assert.Equal(7, db.Model.FindEntityType(typeof(EventScheduleItem))!.GetProperties().Count());
        Assert.Equal(10, db.Model.FindEntityType(typeof(EventRegistration))!.GetProperties().Count());
        Assert.All(events, entity =>
        {
            foreach (var name in new[] { "FeeAmount", "Currency", "UnitId", "Mode", "ChargeRuleId", "AudienceJson", "BillingStatus", "PaymentIntentId", "RefundId" }) Assert.Null(entity.FindProperty(name));
        });
        var registration = db.Model.FindEntityType(typeof(EventRegistration))!;
        Assert.Contains(registration.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "EventId", "AccountId" }));
        Assert.Contains(registration.GetIndexes(), i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { "EventId", "Status" }));
        var assembly = db.GetService<IMigrationsAssembly>(); Assert.Equal(5, assembly.Migrations.Count(m => !m.Key.EndsWith("_AddCommunityEventCheckIn")));
        var migration = assembly.CreateMigration(assembly.Migrations.Single(m => m.Key.EndsWith("_AddCommunityEvents")).Value, db.Database.ProviderName!);
        var tables = migration.UpOperations.OfType<CreateTableOperation>().ToArray();
        Assert.Equal(new[] { "event_registrations", "event_schedule_items", "events" }, tables.Select(t => t.Name).Order().ToArray());
        Assert.Equal(2, tables.Sum(t => t.ForeignKeys.Count)); Assert.All(migration.UpOperations, op => Assert.True(op is CreateTableOperation or CreateIndexOperation));
        Assert.False(db.Database.HasPendingModelChanges());
        await using var h = new ContentTestHost(useEventFake: true); using var admin = await h.InitializeAsync();
        var swagger = await Read<JsonElement>(await admin.GetAsync("/swagger/v1/swagger.json")); var paths = swagger.GetProperty("paths");
        foreach (var suffix in new[] { "", "/{eventId}", "/{eventId}/publish", "/{eventId}/open", "/{eventId}/close", "/{eventId}/cancel", "/{eventId}/complete", "/available", "/{eventId}/registrations", "/{eventId}/registrations/me", "/{eventId}/registrations/me/cancel" })
            Assert.True(paths.TryGetProperty("/api/tenants/{tenantId}/events" + suffix, out _));
        Assert.DoesNotContain(paths.EnumerateObject(), p => p.Name.Contains("mark-paid") || p.Name.Contains("ai-planning"));
    }
}
