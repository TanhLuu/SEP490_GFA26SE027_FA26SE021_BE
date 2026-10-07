using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceCreated;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Voting;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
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
    public async Task EmptyDatabaseMigrationsPhysicalInventoryForeignKeysAndDeleteRules()
    {
        output.WriteLine(fixture.Version);
        Assert.True(fixture.WasEmpty);
        await using var db = fixture.NewDb();
        Assert.Equal(6, fixture.Migrations.Length);
        Assert.Equal(fixture.Migrations, await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var tables = (await fixture.Query("SELECT tablename FROM pg_tables WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory' ORDER BY tablename")).Select(r => r[0]).ToArray();
        Assert.Equal(24, tables.Length);
        Assert.Equal(db.Model.GetEntityTypes().Select(e => e.GetTableName()!).Order(), tables);
        var keys = await fixture.Query("""
            SELECT c.conname, n.nspname, s.relname, nt.nspname, t.relname, c.confdeltype::text
            FROM pg_constraint c JOIN pg_class s ON s.oid=c.conrelid JOIN pg_namespace n ON n.oid=s.relnamespace
            JOIN pg_class t ON t.oid=c.confrelid JOIN pg_namespace nt ON nt.oid=t.relnamespace
            WHERE c.contype='f' AND n.nspname='public'
            """);
        Assert.Equal(23, keys.Count);
        string[] cascadingChildren = ["article_audiences", "article_media", "survey_audiences", "survey_questions",
            "survey_options", "voting_options", "event_schedule_items"];
        Assert.All(keys, row =>
        {
            Assert.Equal("public", row[3]); Assert.Contains(row[4], tables);
            Assert.Equal(cascadingChildren.Contains(row[2]) ? "c" : "r", row[5]);
        });
        Assert.Empty(await fixture.Query("SELECT foreign_table_name FROM information_schema.foreign_tables"));
        Assert.Empty(await fixture.Query("SELECT srvname FROM pg_foreign_server"));
        Assert.Equal("read committed", (await fixture.Query("SHOW default_transaction_isolation"))[0][0]);
    }

    [PostgresFact]
    public async Task PhysicalTypesJsonbAndUtcTimestampRoundTrip()
    {
        var types = (await fixture.Query("""
            SELECT c.relname, a.attname, format_type(a.atttypid, a.atttypmod)
            FROM pg_attribute a JOIN pg_class c ON c.oid=a.attrelid JOIN pg_namespace n ON n.oid=c.relnamespace
            WHERE n.nspname='public' AND a.attnum>0 AND NOT a.attisdropped
            """)).ToDictionary(r => r[0] + "." + r[1], r => r[2]);
        foreach (var (column, type) in new Dictionary<string, string>
        {
            ["checkin_tokens.token_hash"] = "bytea",
            ["inbox_messages.payload"] = "jsonb",
            ["outbox_messages.payload"] = "jsonb",
            ["survey_answers.number_value"] = "numeric(20,4)",
            ["voting_sessions.threshold_percent"] = "numeric(5,2)",
            ["events.version"] = "bigint",
            ["events.event_id"] = "uuid",
            ["events.starts_at"] = "timestamp with time zone",
            ["events.payment_required"] = "boolean",
            ["events.title"] = "character varying(250)",
            ["events.description"] = "text"
        }) Assert.Equal(type, types[column]);
        foreach (var externalId in new[] { "events.tenant_id", "events.created_by_account_id", "event_registrations.account_id",
            "event_registrations.company_id", "event_registrations.membership_id", "event_registrations.billing_invoice_id",
            "vote_eligibilities.membership_id" })
            Assert.Equal("uuid", types[externalId]);
        const string payload = """{"nested":{"amount":12.5,"ok":true},"items":[1,"two",null]}""";
        var first = new MessageData(Guid.NewGuid(), "TestPayload", 1, payload, Now);
        var second = first with { EventId = Guid.NewGuid() };
        var e = Event.Create(Guid.NewGuid(), Guid.NewGuid(), new("UTC", Now, Now.AddHours(1), "PUBLIC"), Now);
        await using (var db = fixture.NewDb())
        {
            db.Events.Add(e); db.OutboxMessages.Add(OutboxMessage.CreatePending(first));
            db.InboxMessages.Add(InboxMessage.Receive(second, "test", Now));
            await db.SaveChangesAsync();
        }
        await using var read = fixture.NewDb();
        var actual = await read.Events.SingleAsync(x => x.EventId == e.EventId);
        Assert.Equal(Now, actual.StartsAt); Assert.Equal(TimeSpan.Zero, actual.StartsAt.Offset);
        foreach (var json in new[] { (await read.OutboxMessages.SingleAsync(x => x.EventId == first.EventId)).Payload,
            (await read.InboxMessages.SingleAsync(x => x.EventId == second.EventId)).Payload })
        {
            using var doc = JsonDocument.Parse(json);
            Assert.Equal(12.5m, doc.RootElement.GetProperty("nested").GetProperty("amount").GetDecimal());
            Assert.True(doc.RootElement.GetProperty("nested").GetProperty("ok").GetBoolean());
            Assert.Equal("two", doc.RootElement.GetProperty("items")[1].GetString());
            Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("items")[2].ValueKind);
        }
    }

    [PostgresFact]
    public async Task CriticalPhysicalUniqueKeysAndTokenHashAreEnforced()
    {
        var indexes = (await fixture.Query("SELECT indexname,indexdef FROM pg_indexes WHERE schemaname='public'")).ToDictionary(r => r[0], r => r[1]);
        foreach (var (name, columns) in new Dictionary<string, string>
        {
            ["ux_article_audiences_article_type_target"] = "(article_id, audience_type, audience_id)",
            ["ux_survey_answers_response_question"] = "(response_id, question_id)",
            ["ux_vote_eligibilities_session_membership"] = "(voting_session_id, membership_id)",
            ["ux_vote_participations_eligibility"] = "(vote_eligibility_id)",
            ["ux_event_registrations_event_account"] = "(event_id, account_id)",
            ["ux_checkin_tokens_token_hash"] = "(token_hash)",
            ["ux_attendances_event_registration"] = "(event_id, registration_id)"
        })
        {
            Assert.Contains("UNIQUE", indexes[name]); Assert.Contains(columns, indexes[name]);
        }
        var keys = (await fixture.Query("""
            SELECT t.relname, pg_get_constraintdef(c.oid) FROM pg_constraint c JOIN pg_class t ON t.oid=c.conrelid
            JOIN pg_namespace n ON n.oid=t.relnamespace WHERE c.contype='p' AND n.nspname='public'
            """)).ToDictionary(r => r[0], r => r[1]);
        Assert.Equal("PRIMARY KEY (answer_id, option_id)", keys["survey_answer_options"]);
        Assert.Equal("PRIMARY KEY (client_operation_id)", keys["offline_checkin_operations"]);
        Assert.Equal("PRIMARY KEY (event_id)", keys["inbox_messages"]);
        await using var host = fixture.Host(new Clock());
        var seeded = await SeedCheckIn(host);
        var hash = CheckInSecrets.Generate().Hash;
        await using (var db = fixture.NewDb())
        {
            db.CheckInTokens.Add(CheckInToken.Issue(seeded.Registration.RegistrationId, hash, Now, Now.AddHours(1)));
            await db.SaveChangesAsync();
        }
        await using (var duplicate = fixture.NewDb())
        {
            duplicate.CheckInTokens.Add(CheckInToken.Issue(seeded.Registration.RegistrationId, hash, Now, Now.AddHours(1)));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());
            var pg = Assert.IsType<PostgresException>(error.InnerException);
            Assert.Equal("23505", pg.SqlState); Assert.Equal("ux_checkin_tokens_token_hash", pg.ConstraintName);
        }
        await using var verify = fixture.NewDb();
        Assert.Equal(1, await verify.CheckInTokens.CountAsync(x => x.RegistrationId == seeded.Registration.RegistrationId));
    }

    [PostgresFact]
    public async Task ConcurrentVotingOpenCommitsExactlyOneSnapshot()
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
        Assert.Equal("OPEN", session.Status); Assert.Equal(Now, session.EligibilitySnapshottedAt);
        var ids = await db.VoteEligibilities.Where(x => x.VotingSessionId == s.VotingSessionId).Select(x => x.VoteEligibilityId).ToArrayAsync();
        Assert.Equal(2, ids.Length);
        Assert.Equal(2, await db.VoteParticipations.CountAsync(x => ids.Contains(x.VoteEligibilityId)));
        Assert.Empty(await db.Ballots.Where(x => x.VotingSessionId == s.VotingSessionId).ToArrayAsync());
    }

    [PostgresFact]
    public async Task SameMembershipConcurrentVotesCommitOneBallotAndFailureRollsBackParticipation()
    {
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
    public async Task DifferentMembershipsBothVoteSuccessfully()
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        var account2 = Guid.NewGuid(); var member2 = Guid.NewGuid();
        host.Voting.AccountMemberships[account2] = member2;
        host.Voting.Eligible = [host.Voting.Member, member2];
        using var a = host.Client("BUSINESS_OWNER"); using var b = host.Client("BUSINESS_OWNER", account: account2, company: Guid.NewGuid());
        var s = await SeedVoting(host);
        gate.Arm();
        var responses = await Task.WhenAll(Cast(host, a, s), Cast(host, b, s));
        foreach (var response in responses) Assert.True((await Read<VoteReceipt>(response)).Accepted);
        Raced(gate); await AssertVoting(s, 2);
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
    public Task FreeCapacityOneNeverOversubscribes() => CapacityRace(false);

    [PostgresFact]
    public Task PaidPendingPaymentHoldsOneSeatAndCreatesOneOutbox() => CapacityRace(true);

    [PostgresFact]
    public async Task PaidRegistrationAndOutboxRollbackTogetherOnInsertFailure()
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
        Assert.Equal("PENDING_PAYMENT", (await verify.EventRegistrations.SingleAsync(x => x.EventId == e.EventId)).Status);
        Assert.Equal(1, await verify.OutboxMessages.CountAsync(x => x.AggregateId == success.RegistrationId));
    }

    [PostgresFact]
    public async Task BillingInboxDuplicateAndCompetingPaymentDeliveriesAreIdempotent()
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
            Assert.Equal("PENDING_PAYMENT", row.Status); Assert.Equal(registration.Version + 1, row.Version);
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
        Assert.Equal("CONFIRMED", final.Status); Assert.Equal(registration.Version + 2, final.Version);
        Assert.Equal(4, await verify.InboxMessages.CountAsync(x => x.AggregateId == registration.RegistrationId));
        Assert.Equal(1, await verify.OutboxMessages.CountAsync(x => x.AggregateId == registration.RegistrationId));
        Assert.Equal(1, await verify.EventRegistrations.CountAsync(x => x.EventId == e.EventId && (x.Status == "CONFIRMED" || x.Status == "PENDING_PAYMENT")));
    }

    [PostgresFact]
    public async Task ConcurrentQrCreatesOneAttendanceAndStableDuplicateReceipt()
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var owner = host.Client("BUSINESS_OWNER");
        var seed = await SeedCheckIn(host);
        var token = await Token(host, owner, seed.Event);
        gate.Arm();
        var results = await Task.WhenAll(Qr(host, owner, seed.Event, token), Qr(host, owner, seed.Event, token));
        var receipts = await Task.WhenAll(results.Select(Read<CheckInReceipt>));
        Assert.Single(receipts, r => !r.Duplicate); Assert.Single(receipts, r => r.Duplicate); Raced(gate);
        Assert.Equal(receipts[0].CheckedInAt, receipts[1].CheckedInAt);
        Assert.Equal("QR", (await AttendanceFor(seed.Event)).Method);
    }

    [PostgresFact]
    public async Task QrManualRaceAndDatabaseUniqueGuardKeepOneAttendance()
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var owner = host.Client("BUSINESS_OWNER"); using var staff = host.Client();
        var seed = await SeedCheckIn(host);
        var token = await Token(host, owner, seed.Event);
        gate.Arm();
        var results = await Task.WhenAll(Qr(host, owner, seed.Event, token), Manual(host, staff, seed));
        var receipts = await Task.WhenAll(results.Select(Read<CheckInReceipt>));
        Assert.Single(receipts, r => !r.Duplicate); Assert.Single(receipts, r => r.Duplicate); Raced(gate);
        Assert.Equal(receipts[0].Duplicate ? "MANUAL" : "QR", (await AttendanceFor(seed.Event)).Method);

        // Exercise the final DB uniqueness guard without the Event root lock/pre-check.
        var direct = await SeedCheckIn(host);
        var insertGate = new PostgresRaceGate("INSERT INTO attendances");
        insertGate.Arm();
        async Task<(Attendance Attendance, bool Duplicate)> Insert(string method)
        {
            await using var db = fixture.NewDb(insertGate);
            await using var tx = await db.Database.BeginTransactionAsync();
            var result = await new CheckInRepository(db).InsertAttendanceAsync(Attendance.Create(direct.Event, direct.Registration,
                Now, method, method == "MANUAL" ? host.Account : null), default);
            await tx.CommitAsync();
            return result;
        }
        var inserts = await Task.WhenAll(Insert("QR"), Insert("MANUAL"));
        Assert.Single(inserts, x => x.Duplicate); Assert.Single(inserts, x => !x.Duplicate); Raced(insertGate);
        Assert.Equal(inserts[0].Attendance.AttendanceId, inserts[1].Attendance.AttendanceId);
        await AttendanceFor(direct.Event);
    }

    [PostgresFact]
    public async Task OfflineOnlineRaceRecordsDeterministicOfflineOutcome()
    {
        var gate = new PostgresRaceGate();
        await using var host = fixture.Host(new Clock(), gate);
        using var staff = host.Client();
        var seed = await SeedCheckIn(host); var request = Operation(seed.Registration);
        gate.Arm();
        var responses = await Task.WhenAll(Offline(host, staff, seed.Event, request), Manual(host, staff, seed));
        var offline = await Read<OfflineReceipt>(responses[0]); var online = await Read<CheckInReceipt>(responses[1]);
        Raced(gate);
        Assert.Equal(online.Duplicate ? "ACCEPTED" : "DUPLICATE", offline.Result);
        Assert.Equal(online.Duplicate ? "OFFLINE_SYNC" : "MANUAL", (await AttendanceFor(seed.Event)).Method);
        await using var db = fixture.NewDb();
        Assert.Equal(offline.Result, (await db.OfflineCheckInOperations.SingleAsync(x => x.ClientOperationId == request.ClientOperationId)).Result);
    }

    [PostgresFact]
    public async Task SameOfflineOperationConcurrentAndSequentialRetriesHaveOneEffect()
    {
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

    [PostgresFact]
    public async Task ConflictingOfflinePayloadCannotOverwriteWinner()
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
        var e = Event.Create(h.Tenant, h.Account, new("PostgreSQL event", start, start.AddHours(2), "PUBLIC", paid, capacity), Now.AddDays(-1));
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
            "INTERNAL_ONLY", "NONE", null, [new("A"), new("B")]), Now.AddDays(-1));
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
        Assert.Single(registrations, x => x.Status == "WAITLISTED");
        var occupied = Assert.Single(registrations, x => x.Status == (paid ? "PENDING_PAYMENT" : "CONFIRMED"));
        await using var db = fixture.NewDb();
        Assert.Equal(2, await db.EventRegistrations.CountAsync(x => x.EventId == e.EventId));
        Assert.Equal(1, await db.EventRegistrations.CountAsync(x => x.EventId == e.EventId && (x.Status == "PENDING_PAYMENT" || x.Status == "CONFIRMED")));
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
    private static async Task<TokenReceipt> Token(ContentTestHost h, HttpClient c, Event e) =>
        await Read<TokenReceipt>(await c.PostAsync(EventPath(h, e) + "/registrations/me/checkin-token", null));
    private static Task<HttpResponseMessage> Qr(ContentTestHost h, HttpClient c, Event e, TokenReceipt token) =>
        c.PostAsJsonAsync(EventPath(h, e) + "/check-in/qr", new QrRequest(token.Token));
    private static Task<HttpResponseMessage> Manual(ContentTestHost h, HttpClient c, (Event Event, EventRegistration Registration) seed) =>
        c.PostAsync(EventPath(h, seed.Event) + $"/registrations/{seed.Registration.RegistrationId}/check-in/manual", null);
    private static OfflineRequest Operation(EventRegistration r) => new(Guid.NewGuid(), r.RegistrationId, "pg-device", Now);
    private static Task<HttpResponseMessage> Offline(ContentTestHost h, HttpClient c, Event e, OfflineRequest request) =>
        c.PostAsJsonAsync(EventPath(h, e) + "/check-in/offline-sync", request);
}
