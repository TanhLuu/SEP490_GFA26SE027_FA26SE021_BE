using BizConnect.CommunityEvent.Domain;
using System.Net;
using System.Net.Http.Json;
using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceCreated;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Voting;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Abstractions;

namespace BizConnect.CommunityEvent.IntegrationTests;

[Collection("PostgreSQL")]
[Trait("Category", "PostgreSQL")]
public sealed class PostgresVerificationTests(PostgresFixture fixture, ITestOutputHelper output)
{
    [PostgresFact]
    public async Task ManagementCardsFilterBeforePagingAndCountOnlyConfirmedRegistrations()
    {
        await using var host = fixture.Host(new Clock()); using var admin = host.Client();
        var free = await SeedEvent(host, capacity: 3);
        var paid = await SeedEvent(host, paid: true, capacity: 1);
        var confirmed = EventRegistration.Create(free, Guid.NewGuid(), Guid.NewGuid(), null, 0, Now);
        var cancelled = EventRegistration.Create(free, Guid.NewGuid(), Guid.NewGuid(), null, 1, Now);
        cancelled.Cancel(free, Now);
        var pending = EventRegistration.Create(paid, Guid.NewGuid(), Guid.NewGuid(), null, 0, Now);
        var waitlisted = EventRegistration.Create(paid, Guid.NewGuid(), Guid.NewGuid(), null, 1, Now);
        await using (var db = host.NewDb())
        {
            db.EventRegistrations.AddRange(confirmed, cancelled, pending, waitlisted);
            db.Events.Add(Event.Create(host.Tenant, host.Account, new("Draft", Now.AddHours(1), Now.AddHours(2), ContentVisibility.PUBLIC, false), Now));
            await db.SaveChangesAsync();
        }
        await using var other = fixture.Host(new Clock()); await SeedEvent(other);
        var route = $"/api/tenants/{host.Tenant}/events";
        var events = await Read<PageResult<EventSummary>>(await admin.GetAsync(route + "?status=OPEN&pageSize=1"));
        Assert.Equal(2, events.TotalCount); Assert.Single(events.Items);
        var all = await Read<PageResult<EventSummary>>(await admin.GetAsync(route + "?status=OPEN"));
        Assert.Equal(1, all.Items.Single(e => e.EventId == free.EventId).RegisteredCount);
        Assert.Equal(3, all.Items.Single(e => e.EventId == free.EventId).Capacity);
        Assert.Equal(0, all.Items.Single(e => e.EventId == paid.EventId).RegisteredCount);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(route + "?status=INVALID")).StatusCode);
        var draft = await SeedVoting(host, open: false); await SeedVoting(host);
        var voting = $"/api/tenants/{host.Tenant}/voting-sessions";
        var sessions = await Read<PageResult<VotingSummary>>(await admin.GetAsync(voting + "?status=DRAFT&pageSize=1"));
        Assert.Equal(1, sessions.TotalCount); Assert.Equal(draft.VotingSessionId, Assert.Single(sessions.Items).VotingSessionId);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(voting + "?status=INVALID")).StatusCode);
    }

    [PostgresFact]
    public async Task EmptyDatabaseMigrationsPhysicalInventoryForeignKeysAndDeleteRules()
    {
        output.WriteLine(fixture.Version);
        Assert.True(fixture.WasEmpty);
        await using var db = fixture.NewDb();
        Assert.NotEmpty(fixture.Migrations);
        Assert.Equal(fixture.Migrations, await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var tables = (await fixture.Query("SELECT tablename FROM pg_tables WHERE schemaname = 'public' AND tablename NOT IN ('__EFMigrationsHistory', 'community_tenant_schemas') ORDER BY tablename")).Select(r => r[0]).ToArray();
        var physicalModel = db.Model.GetRelationalModel().Tables.Where(table => table.Schema is null or "public").ToArray();
        Assert.Equal(physicalModel.Length, tables.Length);
        Assert.Equal(physicalModel.Sum(table => table.Columns.Count()).ToString(), (await fixture.Query("SELECT count(*) FROM information_schema.columns WHERE table_schema = 'public' AND table_name NOT IN ('__EFMigrationsHistory', 'community_tenant_schemas')"))[0][0]);
        Assert.Equal(db.Model.GetEntityTypes().Select(e => e.GetTableName()!).Order(), tables);
        var keys = await fixture.Query("""
            SELECT c.conname, n.nspname, s.relname, nt.nspname, t.relname, c.confdeltype::text
            FROM pg_constraint c JOIN pg_class s ON s.oid=c.conrelid JOIN pg_namespace n ON n.oid=s.relnamespace
            JOIN pg_class t ON t.oid=c.confrelid JOIN pg_namespace nt ON nt.oid=t.relnamespace
            WHERE c.contype='f' AND n.nspname='public'
            """);
        Assert.Equal(physicalModel.Sum(table => table.ForeignKeyConstraints.Count()), keys.Count);
        string[] cascadingChildren = ["article_media", "survey_audiences", "survey_questions",
            "survey_options", "voting_options", "event_schedule_items", "article_reads", "article_revisions"];
        Assert.All(keys, row =>
        {
            Assert.Equal("public", row[3]); Assert.Contains(row[4], tables);
            Assert.Equal(cascadingChildren.Contains(row[2]) ? "c" : "r", row[5]);
        });
        Assert.Empty(await fixture.Query("SELECT foreign_table_name FROM information_schema.foreign_tables"));
        Assert.Empty(await fixture.Query("SELECT srvname FROM pg_foreign_server"));
        Assert.Equal("read committed", (await fixture.Query("SHOW default_transaction_isolation"))[0][0]);
    }

    private async Task ConcurrentVotingOpenCommitsExactlyOneSnapshot()
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var admin = host.Client();
        host.Voting.Eligible = [host.Voting.Member, Guid.NewGuid(), host.Voting.Member];
        var s = await SeedVoting(host, open: false);
        gate.Arm();
        var responses = await Task.WhenAll(admin.PostAsJsonAsync(VotePath(host, s) + "/open", new VotingEligibilityRequest()),
            admin.PostAsJsonAsync(VotePath(host, s) + "/open", new VotingEligibilityRequest()));
        await OneSuccessOneConflict(responses); Raced(gate);
        await using var db = fixture.NewDb();
        var session = await db.VotingSessions.SingleAsync(x => x.VotingSessionId == s.VotingSessionId);
        Assert.Equal(VotingSessionStatus.OPEN, session.Status); Assert.Equal(Now, session.EligibilitySnapshottedAt);
        var ids = await db.VoteEligibilities.Where(x => x.VotingSessionId == s.VotingSessionId).Select(x => x.VoteEligibilityId).ToArrayAsync();
        Assert.Equal(2, ids.Length);
        Assert.Equal(2, await db.VoteParticipations.CountAsync(x => ids.Contains(x.VoteEligibilityId)));
        Assert.Empty(await db.Ballots.Where(x => x.VotingSessionId == s.VotingSessionId).ToArrayAsync());
    }

    [PostgresFact]
    public async Task SameMembershipConcurrentVotesCommitOneBallotAndFailureRollsBackParticipation()
    {
        await ConcurrentVotingOpenCommitsExactlyOneSnapshot();
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var owner = host.Client("BUSINESS_OWNER");
        var s = await SeedVoting(host);
        gate.Arm();
        var results = await Task.WhenAll(Cast(host, owner, s), Cast(host, owner, s));
        await OneSuccessOneConflict(results); Raced(gate);
        await AssertVoting(s, 1);
        var rollback = await SeedVoting(host);
        host.Sql.FailAfterInsertTable = "ballots";
        using var failure = await Cast(host, owner, rollback);
        Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
        host.Sql.FailAfterInsertTable = null;
        await AssertVoting(rollback, 0);
    }

    [PostgresFact]
    public async Task DuplicateAccountRegistrationReturnsSanitizedConflict()
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var owner = host.Client("BUSINESS_OWNER");
        var e = await SeedEvent(host);
        gate.Arm();
        var responses = await Task.WhenAll(Register(host, owner, e), Register(host, owner, e));
        await OneSuccessOneConflict(responses); Raced(gate);
        await using var db = fixture.NewDb();
        Assert.Equal(1, await db.EventRegistrations.CountAsync(x => x.EventId == e.EventId));
    }

    [PostgresFact]
    public async Task PaidPendingPaymentHoldsOneSeatAndCreatesOneOutbox()
    {
        await CapacityRace(true);
        await PaidRegistrationAndOutboxRollbackTogetherOnInsertFailure();
        await BillingInboxDuplicateAndCompetingPaymentDeliveriesAreIdempotent();
    }

    private async Task PaidRegistrationAndOutboxRollbackTogetherOnInsertFailure()
    {
        await using var host = fixture.Host(new Clock());
        using var owner = host.Client("BUSINESS_OWNER");
        var e = await SeedEvent(host, true);
        host.Sql.FailAfterOutboxInsert = true;
        using var failure = await Register(host, owner, e);
        Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
        Assert.Contains(host.Sql.Commands, x => x.Replace("\"", "").Contains("INSERT INTO outbox_messages"));
        await using (var db = fixture.NewDb())
        {
            Assert.Empty(await db.EventRegistrations.Where(x => x.EventId == e.EventId).ToArrayAsync());
            Assert.DoesNotContain(await db.OutboxMessages.ToArrayAsync(), x => x.Payload.Contains(e.EventId.ToString()));
        }
        host.Sql.FailAfterOutboxInsert = false;
        var success = await Read<EventRegistrationDto>(await Register(host, owner, e));
        await using var verify = fixture.NewDb();
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, (await verify.EventRegistrations.SingleAsync(x => x.EventId == e.EventId)).Status);
        Assert.Equal(1, await verify.OutboxMessages.CountAsync(x => x.AggregateId == success.RegistrationId));
    }

    private async Task BillingInboxDuplicateAndCompetingPaymentDeliveriesAreIdempotent()
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var owner = host.Client("BUSINESS_OWNER");
        var e = await SeedEvent(host, true, 1);
        var registration = await Read<EventRegistrationDto>(await Register(host, owner, e));
        var invoice = Guid.NewGuid();
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeeInvoiceCreated", 1, host.Tenant, e.EventId,
            registration.RegistrationId, registration.AccountId, registration.CompanyId, invoice, Now);
        gate.Arm();
        await Task.WhenAll(Handle(host, notice), Handle(host, notice)); Raced(gate);
        await using (var db = fixture.NewDb())
        {
            var row = await db.EventRegistrations.SingleAsync(x => x.RegistrationId == registration.RegistrationId);
            Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, row.Status); Assert.Equal(registration.Version + 1, row.Version);
            Assert.Equal(1, await db.InboxMessages.CountAsync(x => x.EventId == notice.IntegrationEventId));
        }
        var payment = notice with { IntegrationEventId = Guid.NewGuid(), Kind = "EventFeePaymentVerified" };
        gate.Arm();
        await Task.WhenAll(Handle(host, payment), Handle(host, payment)); Raced(gate);
        var other = payment with { IntegrationEventId = Guid.NewGuid() };
        var third = payment with { IntegrationEventId = Guid.NewGuid() };
        gate.Arm();
        await Task.WhenAll(Handle(host, other), Handle(host, third)); Raced(gate);
        await using var verify = fixture.NewDb();
        var final = await verify.EventRegistrations.SingleAsync(x => x.EventId == e.EventId);
        Assert.Equal(EventRegistrationStatus.CONFIRMED, final.Status); Assert.Equal(registration.Version + 2, final.Version);
        Assert.Equal(4, await verify.InboxMessages.CountAsync(x => x.AggregateId == registration.RegistrationId));
        Assert.Equal(1, await verify.OutboxMessages.CountAsync(x => x.AggregateId == registration.RegistrationId));
        Assert.Equal(1, await verify.EventRegistrations.CountAsync(x => x.EventId == e.EventId && (x.Status == EventRegistrationStatus.CONFIRMED || x.Status == EventRegistrationStatus.PENDING_PAYMENT)));
    }

    [PostgresFact]
    public async Task ConcurrentQrCreatesOneAttendanceAndStableDuplicateReceipt()
    {
        await QrManualRaceAndDatabaseUniqueGuardKeepOneAttendance();

        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var owner = host.Client("BUSINESS_OWNER");
        var seed = await SeedCheckIn(host);
        var code = await VenueCode(host, seed.Event);
        gate.Arm();
        var results = await Task.WhenAll(Qr(host, owner, seed.Event, code), Qr(host, owner, seed.Event, code));
        var receipts = await Task.WhenAll(results.Select(Read<CheckInReceipt>));
        Assert.Single(receipts, r => !r.Duplicate); Assert.Single(receipts, r => r.Duplicate); Raced(gate);
        Assert.Equal(receipts[0].CheckedInAt, receipts[1].CheckedInAt);
        Assert.Equal(AttendanceMethod.QR, (await AttendanceFor(seed.Event)).Method);
    }

    private async Task QrManualRaceAndDatabaseUniqueGuardKeepOneAttendance()
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var owner = host.Client("BUSINESS_OWNER"); using var staff = host.Client();
        var seed = await SeedCheckIn(host);
        var code = await VenueCode(host, seed.Event);
        gate.Arm();
        var results = await Task.WhenAll(Qr(host, owner, seed.Event, code), Manual(host, staff, seed));
        var receipts = await Task.WhenAll(results.Select(Read<CheckInReceipt>));
        Assert.Single(receipts, r => !r.Duplicate); Assert.Single(receipts, r => r.Duplicate); Raced(gate);
        Assert.Equal(receipts[0].Duplicate ? AttendanceMethod.MANUAL : AttendanceMethod.QR, (await AttendanceFor(seed.Event)).Method);

        // Exercise the final DB uniqueness guard without the Event root lock/pre-check.
        var direct = await SeedCheckIn(host);
        var insertGate = new PostgresRaceGate("INSERT INTO attendances");
        insertGate.Arm();
        async Task<(Attendance Attendance, bool Duplicate)> Insert(string method)
        {
            await using var db = fixture.NewDb(insertGate);
            await using var tx = await db.Database.BeginTransactionAsync();
            var result = await new CheckInRepository(db).InsertAttendanceAsync(Attendance.Create(direct.Event, direct.Registration,
                Now, EnumText.Parse<AttendanceMethod>(method), method == "MANUAL" ? host.Account : null), default);
            await tx.CommitAsync();
            return result;
        }
        var inserts = await Task.WhenAll(Insert("QR"), Insert("MANUAL"));
        Assert.Single(inserts, x => x.Duplicate); Assert.Single(inserts, x => !x.Duplicate); Raced(insertGate);
        Assert.Equal(inserts[0].Attendance.AttendanceId, inserts[1].Attendance.AttendanceId);
        await AttendanceFor(direct.Event);
    }

    [PostgresFact]
    public async Task SameOfflineOperationConcurrentAndSequentialRetriesHaveOneEffect()
    {
        await ConflictingOfflinePayloadCannotOverwriteWinner();

        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var staff = host.Client();
        var seed = await SeedCheckIn(host); var request = Operation(seed.Registration);
        gate.Arm();
        var responses = await Task.WhenAll(Offline(host, staff, seed.Event, request), Offline(host, staff, seed.Event, request));
        var a = await Read<OfflineReceipt>(responses[0]); var b = await Read<OfflineReceipt>(responses[1]);
        Raced(gate); Assert.Equal(a, b); Assert.Equal("ACCEPTED", a.Result);
        var retry = await Read<OfflineReceipt>(await Offline(host, staff, seed.Event, request));
        Assert.Equal(a, retry);
        await AttendanceFor(seed.Event);
        await using var db = fixture.NewDb();
        Assert.Equal(1, await db.OfflineCheckInOperations.CountAsync(x => x.ClientOperationId == request.ClientOperationId));
    }

    private async Task ConflictingOfflinePayloadCannotOverwriteWinner()
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var staff = host.Client();
        var seed = await SeedCheckIn(host); var first = Operation(seed.Registration); var second = first with { DeviceId = "other-device" };
        gate.Arm();
        var results = await Task.WhenAll(Offline(host, staff, seed.Event, first), Offline(host, staff, seed.Event, second));
        await OneSuccessOneConflict(results); Raced(gate);
        var winner = results[0].IsSuccessStatusCode ? first : second;
        var loser = results[0].IsSuccessStatusCode ? second : first;
        await using var db = fixture.NewDb();
        var stored = await db.OfflineCheckInOperations.SingleAsync(x => x.ClientOperationId == first.ClientOperationId);
        Assert.Equal(winner.DeviceId, stored.DeviceId); Assert.Equal("ACCEPTED", stored.Result);
        using var rejected = await Offline(host, staff, seed.Event, loser);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        var replay = await Read<OfflineReceipt>(await Offline(host, staff, seed.Event, winner));
        Assert.Equal(stored.ReceivedAt, replay.ReceivedAt);
        await AttendanceFor(seed.Event);
    }

    [PostgresFact]
    public async Task ConcurrentCancellationPromotesWaitlistOnce_AndReregistrationPreservesHistory()
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var first = host.Client("BUSINESS_OWNER");
        using var waiting = host.Client("BUSINESS_OWNER", account: Guid.NewGuid(), company: Guid.NewGuid());
        var e = await SeedEvent(host, capacity: 1);
        var original = await Read<EventRegistrationDto>(await Register(host, first, e));
        var queued = await Read<EventRegistrationDto>(await Register(host, waiting, e));
        Assert.Equal(EventRegistrationStatus.WAITLISTED, queued.Status);
        gate.Arm();
        var replies = await Task.WhenAll(first.PostAsJsonAsync(EventPath(host, e) + "/registrations/me/cancel", new EventVersionRequest(original.Version)),
            first.PostAsJsonAsync(EventPath(host, e) + "/registrations/me/cancel", new EventVersionRequest(original.Version)));
        await OneSuccessOneConflict(replies); Raced(gate);
        var replacement = await Read<EventRegistrationDto>(await Register(host, first, e));
        Assert.NotEqual(original.RegistrationId, replacement.RegistrationId); Assert.Equal(EventRegistrationStatus.WAITLISTED, replacement.Status);
        await using var db = fixture.NewDb();
        Assert.Equal(EventRegistrationStatus.CONFIRMED, (await db.EventRegistrations.SingleAsync(r => r.RegistrationId == queued.RegistrationId)).Status);
        Assert.Equal(EventRegistrationStatus.CANCELLED, (await db.EventRegistrations.SingleAsync(r => r.RegistrationId == original.RegistrationId)).Status);
        Assert.Equal(3, await db.EventRegistrations.CountAsync(r => r.EventId == e.EventId));
        Assert.Equal(1, await db.EventRegistrations.CountAsync(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.CONFIRMED));
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 7, 10, 0, 0, TimeSpan.Zero);
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
    private static string EventPath(ContentTestHost h, Event e) => $"/api/tenants/{h.Tenant}/events/{e.EventId}";
    private static string VotePath(ContentTestHost h, VotingSession s) => $"/api/tenants/{h.Tenant}/voting-sessions/{s.VotingSessionId}";
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"Unexpected status {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    private static void Raced(PostgresRaceGate gate) { Assert.Equal(2, gate.Arrivals); Assert.Equal(2, gate.Connections); }
    private static async Task OneSuccessOneConflict(HttpResponseMessage[] responses)
    {
        Assert.Single(responses, r => r.IsSuccessStatusCode);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var body = await conflict.Content.ReadAsStringAsync();
        foreach (var secret in new[] { "23505", "Npgsql", "DbUpdateException", "constraint", "INSERT", "SELECT", "stackTrace" })
            Assert.DoesNotContain(secret, body);
    }
    private static async Task<Event> SeedEvent(ContentTestHost h, bool paid = false, int? capacity = null, bool started = false)
    {
        var start = started ? Now : Now.AddHours(1);
        var e = Event.Create(h.Tenant, h.Account, new("PostgreSQL event", start, start.AddHours(2), ContentVisibility.PUBLIC, paid, capacity, VenueName: "Test venue"), Now.AddDays(-1));
        e.Transition("publish", Now.AddDays(-1)); e.Transition("open", Now.AddDays(-1));
        await using var db = h.NewDb(); db.Events.Add(e); await db.SaveChangesAsync(); return e;
    }
    private static async Task<(Event Event, EventRegistration Registration)> SeedCheckIn(ContentTestHost h)
    {
        var e = await SeedEvent(h, started: true);
        var r = EventRegistration.Create(e, h.Account, h.Company, null, 0, Now.AddHours(-1));
        await using var db = h.NewDb(); db.EventRegistrations.Add(r); await db.SaveChangesAsync(); return (e, r);
    }
    private static async Task<VotingSession> SeedVoting(ContentTestHost h, bool open = true)
    {
        var s = VotingSession.Create(h.Tenant, h.Account, new("PostgreSQL vote", null, Now.AddHours(-1), Now.AddHours(1),
            VotingResultVisibility.INTERNAL_ONLY, "NONE", null, [new("A"), new("B")]), Now.AddDays(-1));
        await using var db = h.NewDb(); db.VotingSessions.Add(s);
        if (open)
        {
            var members = s.Open(h.Voting.Eligible ?? [h.Voting.Member], Now);
            db.VoteEligibilities.AddRange(members); db.VoteParticipations.AddRange(members.Select(x => VoteParticipation.Create(x.VoteEligibilityId)));
        }
        await db.SaveChangesAsync(); return s;
    }
    private async Task AssertVoting(VotingSession s, int voted)
    {
        await using var db = fixture.NewDb();
        var ids = await db.VoteEligibilities.Where(x => x.VotingSessionId == s.VotingSessionId).Select(x => x.VoteEligibilityId).ToArrayAsync();
        var participation = await db.VoteParticipations.Where(x => ids.Contains(x.VoteEligibilityId)).ToArrayAsync();
        Assert.Equal(voted, participation.Count(x => x.HasVoted));
        Assert.All(participation, x => Assert.Equal(x.HasVoted, x.VotedAt.HasValue));
        Assert.Equal(voted, await db.Ballots.CountAsync(x => x.VotingSessionId == s.VotingSessionId));
    }
    private async Task<Attendance> AttendanceFor(Event e)
    {
        await using var db = fixture.NewDb();
        return Assert.Single(await db.Attendances.Where(x => x.EventId == e.EventId).ToArrayAsync());
    }
    private static Task<HttpResponseMessage> Register(ContentTestHost h, HttpClient c, Event e) => c.PostAsync(EventPath(h, e) + "/registrations", null);
    private static Task<HttpResponseMessage> Cast(ContentTestHost h, HttpClient c, VotingSession s) =>
        c.PostAsJsonAsync(VotePath(h, s) + "/votes", new CastVoteRequest(s.Options.First().VotingOptionId));
    private async Task CapacityRace(bool paid)
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var a = host.Client("BUSINESS_OWNER"); using var b = host.Client("BUSINESS_OWNER", account: Guid.NewGuid(), company: Guid.NewGuid());
        var e = await SeedEvent(host, paid, 1); gate.Arm();
        var responses = await Task.WhenAll(Register(host, a, e), Register(host, b, e));
        var registrations = await Task.WhenAll(responses.Select(Read<EventRegistrationDto>)); Raced(gate);
        Assert.Single(registrations, x => x.Status == EventRegistrationStatus.WAITLISTED);
        var occupied = Assert.Single(registrations, x => x.Status == (paid ? EventRegistrationStatus.PENDING_PAYMENT : EventRegistrationStatus.CONFIRMED));
        await using var db = fixture.NewDb();
        Assert.Equal(2, await db.EventRegistrations.CountAsync(x => x.EventId == e.EventId));
        Assert.Equal(1, await db.EventRegistrations.CountAsync(x => x.EventId == e.EventId && (x.Status == EventRegistrationStatus.PENDING_PAYMENT || x.Status == EventRegistrationStatus.CONFIRMED)));
        var ids = registrations.Select(x => x.RegistrationId).ToArray();
        var messages = await db.OutboxMessages.Where(x => ids.Contains(x.AggregateId!.Value)).ToArrayAsync();
        if (paid) Assert.Equal(occupied.RegistrationId, Assert.Single(messages).AggregateId); else Assert.Empty(messages);
    }
    private static async Task Handle(ContentTestHost h, EventFeeNotice notice)
    {
        await using var scope = h.Services.CreateAsyncScope();
        IRequest command = notice.Kind == "EventFeeInvoiceCreated" ? new HandleEventFeeInvoiceCreatedCommand(notice) : new HandleEventFeePaymentVerifiedCommand(notice);
        await scope.ServiceProvider.GetRequiredService<ISender>().Send(command);
    }
    private static Task<VenueCodeDto> VenueCode(ContentTestHost h, Event e) =>
        Task.FromResult(VenueCodes.Issue(new byte[32], h.Tenant, e.EventId, Now));
    private static Task<HttpResponseMessage> Qr(ContentTestHost h, HttpClient c, Event e, VenueCodeDto code) =>
        c.PostAsJsonAsync(EventPath(h, e) + "/check-in/venue", new VenueCheckInRequest(code.Code));
    private static Task<HttpResponseMessage> Manual(ContentTestHost h, HttpClient c, (Event Event, EventRegistration Registration) seed) =>
        c.PostAsync(EventPath(h, seed.Event) + $"/registrations/{seed.Registration.RegistrationId}/check-in/manual", null);
    private static OfflineRequest Operation(EventRegistration r) => new(Guid.NewGuid(), r.RegistrationId, "pg-device", Now);
    private static Task<HttpResponseMessage> Offline(ContentTestHost h, HttpClient c, Event e, OfflineRequest request) =>
        c.PostAsJsonAsync(EventPath(h, e) + "/check-in/offline-sync", request);
}
