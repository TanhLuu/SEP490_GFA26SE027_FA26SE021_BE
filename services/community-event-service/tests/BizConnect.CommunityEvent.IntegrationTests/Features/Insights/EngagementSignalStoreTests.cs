using BizConnect.CommunityEvent.Application.Features.Insights;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using BizConnect.CommunityEvent.IntegrationTests.Common;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Insights;

[Trait("Flow", "MF06")]
public sealed class EngagementSignalStoreTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task OnlyCheckInsAtEventsThatWentAheadCountAsAttendance()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var company = Guid.NewGuid();
        void Attend(EventStatus status, int daysAgo)
        {
            var starts = now.AddDays(-daysAgo);
            var e = new Event { EventId = Guid.NewGuid(), TenantId = tenant, Title = status.ToString(), Visibility = ContentVisibility.MEMBERS_ONLY,
                Status = status, Capacity = 10, StartsAt = starts, EndsAt = starts.AddHours(2), PaymentRequired = false,
                EventFormat = EventFormat.OFFLINE, VenueName = "Test venue", AddressText = "Test address",
                CreatedByAccountId = Guid.NewGuid(), CreatedAt = starts.AddDays(-10), UpdatedAt = starts.AddDays(-10),
                RegistrationOpensAt = starts.AddDays(-5), RegistrationClosesAt = starts.AddHours(-1) };
            var registration = new EventRegistration { RegistrationId = Guid.NewGuid(), EventId = e.EventId, AccountId = Guid.NewGuid(),
                CompanyId = company, Status = EventRegistrationStatus.CONFIRMED, RegisteredAt = starts.AddDays(-2), Version = 1 };
            db.Events.Add(e);
            db.EventRegistrations.Add(registration);
            db.Attendances.Add(new Attendance { AttendanceId = Guid.NewGuid(), EventId = e.EventId, RegistrationId = registration.RegistrationId,
                CheckedInAt = starts.AddMinutes(5), Method = AttendanceMethod.QR });
        }
        Attend(EventStatus.COMPLETED, 3);
        Attend(EventStatus.COMPLETED, 10);
        Attend(EventStatus.CANCELLED, 5);
        Attend(EventStatus.CANCELLING, 7);
        await db.SaveChangesAsync();

        var signals = await new EngagementSignalStore(db).ReadAsync(
            new ReadEngagementSignalsQuery(tenant, company, now.AddDays(-30), now, Guid.NewGuid(), []), default);

        Assert.Equal(2, signals.Attended);
    }
}
