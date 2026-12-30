using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using BizConnect.CommunityEvent.IntegrationTests.Common;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;
using System.Net.Http.Json;
using System.Text.Json;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Events;

public sealed class ParticipantEventListTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact, Trait("Flow", "MF04")]
    public async Task ParticipantViewsShowWhatIsAheadSoonestFirstAndThePastNewestFirst()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var account = Guid.NewGuid();
        Event Add(string title, EventStatus status, DateTimeOffset starts)
        {
            var e = new Event { VenueName = "Hall", AddressText = "1 Main Street", EventId = Guid.NewGuid(), TenantId = tenant, Title = title, Visibility = ContentVisibility.PUBLIC, Status = status,
                Capacity = 10, StartsAt = starts, EndsAt = starts.AddHours(2), PaymentRequired = false, CreatedByAccountId = Guid.NewGuid(),
                CreatedAt = now.AddDays(-60), UpdatedAt = now.AddDays(-60), RegistrationOpensAt = starts.AddDays(-5), RegistrationClosesAt = starts.AddHours(-1) };
            db.Events.Add(e);
            return e;
        }
        EventRegistration Register(Event e, EventRegistrationStatus status)
        {
            var r = new EventRegistration { RegistrationId = Guid.NewGuid(), EventId = e.EventId, AccountId = account, CompanyId = Guid.NewGuid(),
                Status = status, RegisteredAt = e.StartsAt.AddDays(-2), Version = 1 };
            db.EventRegistrations.Add(r);
            return r;
        }
        var oldOne = Add("Old", EventStatus.COMPLETED, now.AddDays(-30));
        var lastWeek = Add("Last week", EventStatus.COMPLETED, now.AddDays(-7));
        var soon = Add("Soon", EventStatus.OPEN, now.AddDays(1));
        var later = Add("Later", EventStatus.OPEN, now.AddDays(5));
        var cancelling = Add("Cancelling", EventStatus.CANCELLING, now.AddDays(2));
        Register(oldOne, EventRegistrationStatus.CONFIRMED);
        var attended = Register(lastWeek, EventRegistrationStatus.CONFIRMED);
        db.Attendances.Add(new Attendance { AttendanceId = Guid.NewGuid(), EventId = lastWeek.EventId, RegistrationId = attended.RegistrationId, CheckedInAt = lastWeek.StartsAt.AddMinutes(5), Method = AttendanceMethod.QR });
        Register(later, EventRegistrationStatus.WAITLISTED);
        Register(soon, EventRegistrationStatus.CONFIRMED);
        Register(cancelling, EventRegistrationStatus.CONFIRMED);
        db.EventRegistrations.Add(new EventRegistration { RegistrationId = Guid.NewGuid(), EventId = soon.EventId, AccountId = Guid.NewGuid(), CompanyId = Guid.NewGuid(),
            Status = EventRegistrationStatus.PENDING_PAYMENT, RegisteredAt = now, HoldExpiresAt = now.AddMinutes(15), Version = 1 });
        await db.SaveChangesAsync();
        var store = new EventStore(db, Factory.Clock);
        var participant = new EventParticipantContext(tenant, account, Guid.NewGuid(), true, Guid.NewGuid(), true);
        async Task<EventSummary[]> View(string view) => (await store.ListAsync(tenant, new PageRequest(1, 20), participant, default, view)).Items.ToArray();

        var upcoming = await View("upcoming");
        var registered = await View("registered");
        var past = await View("past");

        // An event being cancelled is not offered, but a company registered to it still follows it.
        Assert.Equal(new[] { "Soon", "Later" }, upcoming.Select(x => x.Title));
        Assert.Equal(new[] { "Soon", "Cancelling", "Later" }, registered.Select(x => x.Title));
        Assert.Equal(new[] { "Last week", "Old" }, past.Select(x => x.Title));
        Assert.Equal((EventRegistrationStatus.CONFIRMED, 1), (upcoming[0].RegistrationStatus, upcoming[0].PendingPaymentCount));
        Assert.Equal(EventRegistrationStatus.WAITLISTED, upcoming[1].RegistrationStatus);
        Assert.Equal(lastWeek.StartsAt.AddMinutes(5).UtcDateTime, past[0].CheckedInAt!.Value.UtcDateTime, TimeSpan.FromMilliseconds(1));
        Assert.Null(past[1].CheckedInAt);
        Assert.Equal(soon.RegistrationOpensAt!.Value.UtcDateTime, upcoming[0].RegistrationOpensAt!.Value.UtcDateTime, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task FormatMigrationPreservesLegacyLocationsAndFillsOnlyRequiredBlanks()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // Shadow the current table with a minimal pre-migration table on this connection.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TEMP TABLE events (id int, status text, venue_name text, address_text text, online_url text)
                ON COMMIT DROP;
            INSERT INTO events VALUES
                (1,'PUBLISHED','Hội trường A',NULL,NULL),
                (2,'OPEN','  ','12 Lê Lợi',''),
                (3,'COMPLETED',NULL,NULL,NULL),
                (4,'DRAFT',NULL,NULL,NULL),
                (5,'CANCELLED',NULL,NULL,NULL),
                (6,'CLOSED',NULL,NULL,'https://example.org/meeting');
            """);
        var migration = new Infrastructure.Persistence.Migrations.AddEventFormat();
        var generator = db.GetService<IMigrationsSqlGenerator>();
        foreach (var command in generator.Generate(migration.UpOperations, migration.TargetModel))
            await db.Database.ExecuteSqlRawAsync(command.CommandText);

        var rows = await db.Database.SqlQueryRaw<string>("""
            SELECT concat(event_format, '|', venue_name, '|', address_text, '|', online_url) AS "Value"
            FROM pg_temp.events ORDER BY id
            """).ToArrayAsync();
        Assert.Equal(new[] {
            "OFFLINE|Hội trường A|Chưa cập nhật địa chỉ|",
            "OFFLINE|Chưa cập nhật địa điểm|12 Lê Lợi|",
            "OFFLINE|Chưa cập nhật địa điểm|Chưa cập nhật địa chỉ|",
            "OFFLINE|||", "OFFLINE|||", "ONLINE|||https://example.org/meeting"
        }, rows);
    }

    [Fact, Trait("Flow", "MF04")]
    public async Task OnlineDraftPersistsWithoutLinkAndDatabaseRejectsMixedLocations()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var draft = Domain.Rules.EventRules.Create(tenant, Guid.NewGuid(),
            new("Online draft", now.AddDays(1), now.AddDays(2), Capacity: 20, EventFormat: EventFormat.ONLINE), now);
        db.Events.Add(draft);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var saved = db.Events.Single(e => e.EventId == draft.EventId);
        Assert.Equal(EventFormat.ONLINE, saved.EventFormat);
        Assert.Null(saved.OnlineUrl);
        saved.VenueName = "Hall";
        var error = await Assert.ThrowsAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("ck_events_format", Assert.IsType<Npgsql.PostgresException>(error.InnerException).ConstraintName);
    }
    [Fact, Trait("Flow", "MF04")]
    public async Task ParticipantSeesFormatButOnlyConfirmedRegistrationGetsCurrentMeetingLink()
    {
        var tenant = await TenantAsync();
        Authenticate(tenant, owner: true);
        var now = Factory.Clock.GetUtcNow();
        const string link = "https://meet.example.org/private";
        var meeting = Domain.Rules.EventRules.Create(tenant, Guid.NewGuid(),
            new("Online meeting", now.AddHours(1), now.AddHours(2), Capacity: 20, EventFormat: EventFormat.ONLINE, OnlineUrl: link), now);
        Domain.Rules.EventRules.Transition(meeting, "publish", now);
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        db.Events.Add(meeting);
        await db.SaveChangesAsync();

        var route = $"/api/tenants/{tenant}/events/{meeting.EventId}";
        var before = await Client.GetFromJsonAsync<JsonElement>(route);
        Assert.Equal("ONLINE", before.GetProperty("eventFormat").GetString());
        Assert.True(before.GetProperty("onlineUrlHidden").GetBoolean());
        Assert.DoesNotContain(link, before.GetRawText());

        db.EventRegistrations.Add(new EventRegistration
        {
            RegistrationId = Guid.NewGuid(), EventId = meeting.EventId, AccountId = Factory.Iam.Account,
            CompanyId = Factory.Iam.Company, RegisteredAt = now, Status = EventRegistrationStatus.CONFIRMED
        });
        await db.SaveChangesAsync();
        var confirmed = await Client.GetFromJsonAsync<JsonElement>(route);
        Assert.Equal(link, confirmed.GetProperty("onlineUrl").GetString());

        Factory.Clock.Advance(TimeSpan.FromHours(2));
        var ended = await Client.GetFromJsonAsync<JsonElement>(route);
        Assert.DoesNotContain(link, ended.GetRawText());
    }
}
