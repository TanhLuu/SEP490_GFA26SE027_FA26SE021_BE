using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class CheckInFlowTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 7, 10, 0, 0, TimeSpan.Zero);
    private sealed class Clock : TimeProvider { public DateTimeOffset Now { get; set; } = Start; public override DateTimeOffset GetUtcNow() => Now; }
    private static string Path(ContentTestHost h, Guid e) => $"/api/tenants/{h.Tenant}/events/{e}";
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    private static async Task<(Event Event, EventRegistration Registration)> Seed(ContentTestHost h, bool paid = false, Guid? account = null)
    {
        var e = Event.Create(h.Tenant, h.Account, new("Event", Start, Start.AddHours(2), "PUBLIC", paid), Start.AddHours(-1));
        e.Transition("publish", Start.AddHours(-1)); e.Transition("open", Start.AddHours(-1));
        var r = EventRegistration.Create(e, account ?? h.Account, h.Company, null, 0, Start.AddHours(-1));
        await using var db = h.NewDb(); db.Events.Add(e); db.EventRegistrations.Add(r); await db.SaveChangesAsync(); return (e, r);
    }
    private static async Task<TokenReceipt> Issue(ContentTestHost h, HttpClient owner, Event e) =>
        await Read<TokenReceipt>(await owner.PostAsync(Path(h, e.EventId) + "/registrations/me/checkin-token", null));
    private static Task<HttpResponseMessage> Qr(ContentTestHost h, HttpClient client, Event e, string token) =>
        client.PostAsJsonAsync(Path(h, e.EventId) + "/check-in/qr", new QrRequest(token));
    private static Task<HttpResponseMessage> Manual(ContentTestHost h, HttpClient client, Event e, EventRegistration r) =>
        client.PostAsJsonAsync(Path(h, e.EventId) + $"/registrations/{r.RegistrationId}/check-in/manual", new { checkedInByAccountId = Guid.NewGuid() });
    private static OfflineRequest Operation(EventRegistration r) => new(Guid.NewGuid(), r.RegistrationId, "desk-1", Start);
    private static Task<HttpResponseMessage> Offline(ContentTestHost h, HttpClient client, Event e, OfflineRequest request) =>
        client.PostAsJsonAsync(Path(h, e.EventId) + "/check-in/offline-sync", request);

    [Fact]
    public async Task IssuanceChecksOwnershipReturnsSecretOnceAndPersistsOnlyHashHistory()
    {
        await using var h = new ContentTestHost(useEventFake: true, clock: new Clock()); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var f = await Seed(h); using var stranger = h.Client("BUSINESS_OWNER", account: Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync(Path(h, f.Event.EventId) + "/registrations/me/checkin-token", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PostAsync(Path(h, f.Event.EventId) + $"/registrations/{f.Registration.RegistrationId}/checkin-token", null)).StatusCode);
        var response = await owner.PostAsync(Path(h, f.Event.EventId) + "/registrations/me/checkin-token", null);
        Assert.True(response.Headers.CacheControl!.NoStore); var token = await Read<TokenReceipt>(response);
        await using (var db = h.NewDb())
        {
            var stored = await db.CheckInTokens.SingleAsync(); Assert.Equal(CheckInSecrets.Hash(token.Token), stored.TokenHash);
            Assert.NotEqual(token.Token, Encoding.UTF8.GetString(stored.TokenHash));
            Assert.Empty(await db.OutboxMessages.ToListAsync()); Assert.Empty(await db.InboxMessages.ToListAsync());
        }
        var rotated = await Issue(h, owner, f.Event); Assert.NotEqual(token.Token, rotated.Token);
        await using var verify = h.NewDb(); Assert.Equal(2, await verify.CheckInTokens.CountAsync()); Assert.Equal(1, await verify.CheckInTokens.CountAsync(t => t.RevokedAt == null));
    }

    [Fact]
    public async Task QrCreatesAttendanceWithoutStaffIdentityAndKeepsListsPrivate()
    {
        await using var h = new ContentTestHost(useEventFake: true, clock: new Clock()); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var f = await Seed(h); var token = await Issue(h, owner, f.Event);
        using var stranger = h.Client("BUSINESS_OWNER", account: Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await Qr(h, stranger, f.Event, token.Token)).StatusCode);
        var receipt = await Read<CheckInReceipt>(await Qr(h, owner, f.Event, token.Token)); Assert.True(receipt.Accepted); Assert.False(receipt.Duplicate);
        var own = await Read<AttendanceDto>(await owner.GetAsync(Path(h, f.Event.EventId) + "/registrations/me/attendance")); Assert.Equal("QR", own.Method); Assert.Null(own.CheckedInByAccountId);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(Path(h, f.Event.EventId) + "/attendance")).StatusCode);
        var page = await Read<PageResult<RegistrationCheckInDto>>(await admin.GetAsync(Path(h, f.Event.EventId) + "/attendance/registrations?checkedIn=true&status=CONFIRMED&pageSize=1")); Assert.Single(page.Items);
        var list = await Read<PageResult<AttendanceDto>>(await admin.GetAsync(Path(h, f.Event.EventId) + "/attendance?method=QR&pageSize=1")); Assert.Equal(1, list.TotalCount);
        Assert.DoesNotContain(token.Token, JsonSerializer.Serialize(list));
    }

    [Fact]
    public async Task RevokedExpiredUnknownAndWrongEventTokensFailWithoutAttendance()
    {
        var clock = new Clock(); await using var h = new ContentTestHost(useEventFake: true, clock: clock); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var f = await Seed(h); var token = await Issue(h, owner, f.Event);
        var other = await Seed(h); Assert.Equal(HttpStatusCode.Forbidden, (await Qr(h, owner, other.Event, token.Token)).StatusCode);
        await using (var db = h.NewDb())
        {
            var stored = await db.CheckInTokens.SingleAsync();
            Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync(Path(h, f.Event.EventId) + $"/registrations/{f.Registration.RegistrationId}/checkin-tokens/{stored.CheckInTokenId}/revoke", null)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await Qr(h, owner, f.Event, token.Token)).StatusCode);
        var next = await Issue(h, owner, f.Event); clock.Now = f.Event.EndsAt.AddTicks(1);
        Assert.Equal(HttpStatusCode.Forbidden, (await Qr(h, owner, f.Event, next.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Qr(h, owner, f.Event, CheckInSecrets.Generate().Token)).StatusCode);
        await using var verify = h.NewDb(); Assert.Empty(await verify.Attendances.ToListAsync());
    }

    [Fact]
    public async Task ConcurrentQrAndExactDatabaseUniqueViolationReturnDuplicate()
    {
        await using var h = new ContentTestHost(useEventFake: true, clock: new Clock()); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var f = await Seed(h); var token = await Issue(h, owner, f.Event);
        var responses = await Task.WhenAll(Qr(h, owner, f.Event, token.Token), Qr(h, owner, f.Event, token.Token));
        var receipts = await Task.WhenAll(responses.Select(Read<CheckInReceipt>)); Assert.Single(receipts, r => r.Duplicate); Assert.Single(receipts, r => !r.Duplicate);
        // Bypass the application pre-check to exercise exact unique-constraint recovery.
        await using var db = h.NewDb(); var repository = new CheckInRepository(db);
        var recovered = await new EventRepository(db).WithLockedAsync(h.Tenant, f.Event.EventId,
            e => repository.InsertAttendanceAsync(Attendance.Create(e, f.Registration, Start, "QR"), default), default);
        Assert.True(recovered.Duplicate); Assert.Equal(1, await db.Attendances.CountAsync());
        Assert.False(CheckInConstraints.AttendanceDuplicate(new DbUpdateException("unrelated", new InvalidOperationException("failure"))));
    }

    [Fact]
    public async Task ManualRequiresStaffAndPersistsOnlyAuthenticatedOperator()
    {
        await using var h = new ContentTestHost(useEventFake: true, clock: new Clock()); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var f = await Seed(h); Assert.Equal(HttpStatusCode.Forbidden, (await Manual(h, owner, f.Event, f.Registration)).StatusCode);
        using var unit = h.Client("CUSTOM", scope: "UNIT", checkInPermissions: true);
        using var wrong = h.Client(tenant: Guid.NewGuid());
        foreach (var denied in new[] { unit, wrong }) Assert.Equal(HttpStatusCode.Forbidden, (await Manual(h, denied, f.Event, f.Registration)).StatusCode);
        var staffAccount = Guid.NewGuid();
        using var staff = h.Client("CUSTOM", scope: "TENANT", checkInPermissions: true, account: staffAccount);
        await Read<CheckInReceipt>(await Manual(h, staff, f.Event, f.Registration));
        await using var db = h.NewDb(); var a = await db.Attendances.SingleAsync(); Assert.Equal("MANUAL", a.Method); Assert.Equal(staffAccount, a.CheckedInByAccountId);
        var pending = await Seed(h, paid: true); Assert.Equal(HttpStatusCode.Conflict, (await Manual(h, admin, pending.Event, pending.Registration)).StatusCode);
    }

    [Fact]
    public async Task CrossMethodRaceKeepsOneAttendanceAndCancellationPreservesHistory()
    {
        await using var h = new ContentTestHost(useEventFake: true, clock: new Clock()); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var f = await Seed(h); var token = await Issue(h, owner, f.Event);
        var results = await Task.WhenAll(Qr(h, owner, f.Event, token.Token), Manual(h, admin, f.Event, f.Registration));
        var receipts = await Task.WhenAll(results.Select(Read<CheckInReceipt>)); Assert.Single(receipts, r => r.Duplicate);
        await using (var db = h.NewDb()) { var e = await db.Events.SingleAsync(); e.Transition("cancel", Start); await db.SaveChangesAsync(); }
        Assert.Equal(HttpStatusCode.Conflict, (await Manual(h, admin, f.Event, f.Registration)).StatusCode);
        await using var verify = h.NewDb(); Assert.Single(await verify.Attendances.ToListAsync()); Assert.Single(await verify.CheckInTokens.ToListAsync());
    }

    [Fact]
    public async Task OfflineAcceptedAndAttendanceCommitAtomicallyOrRollBackTogether()
    {
        var clock = new Clock { Now = Start.AddMinutes(5) }; await using var h = new ContentTestHost(useEventFake: true, clock: clock); using var admin = await h.InitializeAsync();
        var f = await Seed(h); var operation = Operation(f.Registration);
        h.Sql.FailAfterInsertTable = "offline_checkin_operations";
        Assert.Equal(HttpStatusCode.InternalServerError, (await Offline(h, admin, f.Event, operation)).StatusCode); h.Sql.FailAfterInsertTable = null;
        await using (var db = h.NewDb()) { Assert.Empty(await db.Attendances.ToListAsync()); Assert.Empty(await db.OfflineCheckInOperations.ToListAsync()); }
        var result = await Read<OfflineReceipt>(await Offline(h, admin, f.Event, operation)); Assert.Equal("ACCEPTED", result.Result); Assert.Equal(clock.Now, result.ReceivedAt);
        await using var verify = h.NewDb(); var a = await verify.Attendances.SingleAsync(); Assert.Equal("OFFLINE_SYNC", a.Method); Assert.Equal(Start, a.CheckedInAt); Assert.Null(a.CheckedInByAccountId);
    }

    [Fact]
    public async Task OfflineRetryReturnsOriginalResultAndConflictingPayloadCannotOverwrite()
    {
        var clock = new Clock(); await using var h = new ContentTestHost(useEventFake: true, clock: clock); using var admin = await h.InitializeAsync();
        var f = await Seed(h); var op = Operation(f.Registration);
        var results = await Task.WhenAll(Offline(h, admin, f.Event, op), Offline(h, admin, f.Event, op));
        var first = await Read<OfflineReceipt>(results[0]); Assert.Equal(first, await Read<OfflineReceipt>(results[1]));
        clock.Now = Start.AddDays(5); Assert.Equal(first, await Read<OfflineReceipt>(await Offline(h, admin, f.Event, op)));
        Assert.Equal(HttpStatusCode.Conflict, (await Offline(h, admin, f.Event, op with { DeviceId = "changed" })).StatusCode);
        await using var db = h.NewDb(); Assert.Single(await db.Attendances.ToListAsync()); Assert.Single(await db.OfflineCheckInOperations.ToListAsync());
    }

    [Fact]
    public async Task OfflineDuplicateRejectedRelationAndTimestampPoliciesArePersistedSafely()
    {
        var clock = new Clock(); await using var h = new ContentTestHost(useEventFake: true, clock: clock); using var admin = await h.InitializeAsync(); using var owner = h.Client("BUSINESS_OWNER");
        var f = await Seed(h); await Read<CheckInReceipt>(await Manual(h, admin, f.Event, f.Registration));
        Assert.Equal("DUPLICATE", (await Read<OfflineReceipt>(await Offline(h, admin, f.Event, Operation(f.Registration)))).Result);
        Assert.Equal(HttpStatusCode.Forbidden, (await Offline(h, owner, f.Event, Operation(f.Registration))).StatusCode);
        var pending = await Seed(h, true);
        Assert.Equal("REJECTED", (await Read<OfflineReceipt>(await Offline(h, admin, pending.Event, Operation(pending.Registration)))).Result);
        foreach (var op in new[] { Operation(f.Registration) with { ClientCheckedInAt = Start.AddYears(-20) }, Operation(f.Registration) with { DeviceId = " " }, Operation(pending.Registration) })
            Assert.Equal("REJECTED", (await Read<OfflineReceipt>(await Offline(h, admin, f.Event, op))).Result);
        clock.Now = f.Event.EndsAt.AddSeconds(1);
        Assert.Equal("REJECTED", (await Read<OfflineReceipt>(await Offline(h, admin, f.Event, Operation(f.Registration)))).Result);
        Assert.Equal(HttpStatusCode.NotFound, (await Offline(h, admin, f.Event, Operation(f.Registration) with { RegistrationId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Offline(h, admin, f.Event, Operation(f.Registration) with { DeviceId = new string('x', 151) })).StatusCode);
        await using var db = h.NewDb(); Assert.Single(await db.Attendances.ToListAsync()); Assert.Equal(5, await db.OfflineCheckInOperations.CountAsync(o => o.Result == "REJECTED"));
    }

    [Fact]
    public async Task CanonicalSchemaHas24Tables23InternalForeignKeysAndOnlyIntendedEndpoints()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        var entities = db.Model.GetEntityTypes().ToArray(); Assert.Equal(24, entities.Length); Assert.Equal(23, entities.Sum(e => e.GetForeignKeys().Count()));
        var token = db.Model.FindEntityType(typeof(CheckInToken))!; Assert.Equal(6, token.GetProperties().Count()); Assert.Equal("bytea", token.FindProperty("TokenHash")!.GetColumnType());
        Assert.Contains(token.GetIndexes(), i => i.IsUnique && i.Properties.Single().Name == "TokenHash"); Assert.DoesNotContain(token.GetIndexes(), i => i.IsUnique && i.Properties.Any(p => p.Name == "RegistrationId"));
        var attendance = db.Model.FindEntityType(typeof(Attendance))!; Assert.Equal(6, attendance.GetProperties().Count());
        Assert.Contains(attendance.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "EventId", "RegistrationId" }));
        var offline = db.Model.FindEntityType(typeof(OfflineCheckInOperation))!; Assert.Equal(7, offline.GetProperties().Count()); Assert.Equal("ClientOperationId", offline.FindPrimaryKey()!.Properties.Single().Name);
        Assert.All(new[] { token, attendance, offline }.SelectMany(e => e.GetForeignKeys()), fk => { Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior); Assert.Contains(fk.PrincipalEntityType, entities); });
        var assembly = db.GetService<IMigrationsAssembly>(); Assert.Equal(6, assembly.Migrations.Count);
        var migration = assembly.CreateMigration(assembly.Migrations.Single(m => m.Key.EndsWith("_AddCommunityEventCheckIn")).Value, db.Database.ProviderName!);
        var tables = migration.UpOperations.OfType<CreateTableOperation>().ToArray(); Assert.Equal(new[] { "attendances", "checkin_tokens", "offline_checkin_operations" }, tables.Select(t => t.Name).Order());
        Assert.Equal(5, tables.Sum(t => t.ForeignKeys.Count)); Assert.All(migration.UpOperations, op => Assert.True(op is CreateTableOperation or CreateIndexOperation)); Assert.False(db.Database.HasPendingModelChanges());
        await using var h = new ContentTestHost(useEventFake: true, clock: new Clock()); using var admin = await h.InitializeAsync();
        var swagger = await Read<JsonElement>(await admin.GetAsync("/swagger/v1/swagger.json")); var paths = swagger.GetProperty("paths");
        foreach (var suffix in new[] { "/registrations/me/checkin-token", "/check-in/qr", "/registrations/{registrationId}/check-in/manual", "/check-in/offline-sync", "/attendance", "/attendance/registrations", "/registrations/me/attendance" })
            Assert.True(paths.TryGetProperty("/api/tenants/{tenantId}/events/{eventId}" + suffix, out _));
        Assert.DoesNotContain(paths.EnumerateObject(), p => p.Name.Contains("ai-planning"));
    }
}
