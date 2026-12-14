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
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Events;

public sealed class ParticipantEventListTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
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
            var e = new Event { EventId = Guid.NewGuid(), TenantId = tenant, Title = title, Visibility = ContentVisibility.PUBLIC, Status = status,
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
}
