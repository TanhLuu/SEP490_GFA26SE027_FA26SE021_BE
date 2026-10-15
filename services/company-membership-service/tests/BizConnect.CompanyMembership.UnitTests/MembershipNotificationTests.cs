using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipNotificationTests
{
    private static Membership Member(DateTimeOffset endsAt) => new()
    {
        MembershipId = Guid.NewGuid(), TenantId = Guid.NewGuid(), CompanyId = Guid.NewGuid(),
        Status = MembershipStatus.ACTIVE, EndsAt = endsAt
    };

    [Fact]
    public void RenewalReminderIsDeterministicPerTermAndThreshold()
    {
        var member = Member(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));
        var now = DateTimeOffset.UtcNow;
        var week = MembershipNotifications.RenewalReminder(member, TimeSpan.FromDays(7), now);
        Assert.Equal(week.EventId, MembershipNotifications.RenewalReminder(member, TimeSpan.FromDays(7), now.AddHours(1)).EventId);
        Assert.NotEqual(week.EventId, MembershipNotifications.RenewalReminder(member, TimeSpan.FromDays(1), now).EventId);
        // A renewed (extended) term gets new reminders.
        member.EndsAt = member.EndsAt!.Value.AddYears(1);
        Assert.NotEqual(week.EventId, MembershipNotifications.RenewalReminder(member, TimeSpan.FromDays(7), now).EventId);
        Assert.Equal(MembershipNotifications.RenewalDue, week.EventType);
        using var payload = JsonDocument.Parse(week.Payload);
        Assert.Equal(member.MembershipId, payload.RootElement.GetProperty("membershipId").GetGuid());
    }

    [Fact]
    public void JoinRejectionFactCarriesTheApplicationScope()
    {
        var application = new MembershipApplication { ApplicationId = Guid.NewGuid(), TenantId = Guid.NewGuid(), CompanyId = Guid.NewGuid() };
        var fact = MembershipNotifications.JoinRejected(application, DateTimeOffset.UtcNow);
        Assert.Equal(MembershipNotifications.JoinRejectedEvent, fact.EventType);
        Assert.Equal(OutboxStatus.PENDING, fact.Status);
        using var payload = JsonDocument.Parse(fact.Payload);
        Assert.Equal(application.ApplicationId, payload.RootElement.GetProperty("applicationId").GetGuid());
        Assert.Equal(application.TenantId, payload.RootElement.GetProperty("tenantId").GetGuid());
    }

    [Fact]
    public void DisplayUsesVietnamTime()
    {
        Assert.Equal("07:30 ngày 02/11/2026", MembershipNotifications.Display(new DateTimeOffset(2026, 11, 2, 0, 30, 0, TimeSpan.Zero)));
    }
}
