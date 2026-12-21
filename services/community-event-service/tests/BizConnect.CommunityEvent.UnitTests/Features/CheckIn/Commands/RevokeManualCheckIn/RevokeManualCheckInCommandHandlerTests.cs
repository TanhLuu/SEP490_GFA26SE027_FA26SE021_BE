using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RevokeManualCheckIn;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Commands.RevokeManualCheckIn;

/// <summary>Only the association administrator may revoke the current manual check-in before the event ends.</summary>
[Trait("Scope", "Core")]
public sealed class RevokeManualCheckInCommandHandlerTests
{
    private readonly EventStore events = new();
    private readonly TestUnit unit = new();
    private readonly TestActor actor = new();
    private readonly TestClock clock = new();
    private readonly CheckInStore store;
    private readonly Attendance attendance;
    private readonly RevokeManualCheckInCommand request;
    private readonly DateTimeOffset endsAt;
    private readonly Guid recipient;

    public RevokeManualCheckInCommandHandlerTests()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var registration = events.SeedRegistration(e);
        EventRules.Transition(e, "close", TestData.Now);
        recipient = registration.AccountId;
        actor.AccountId = Guid.NewGuid();
        endsAt = e.EndsAt;
        clock.Now = e.StartsAt;
        attendance = AttendanceRules.Create(e, registration, clock.Now, AttendanceMethod.MANUAL, TestData.Account);
        store = new(events);
        store.Attendance.Add(attendance);
        request = new(TestData.Tenant, e.EventId, registration.RegistrationId, attendance.AttendanceId, "  Wrong attendee  ");
    }

    private Task<bool> Revoke(RevokeManualCheckInCommand command) =>
        new RevokeManualCheckInCommandHandler(events, events, store, new TestAccess(), actor, clock, unit)
            .Handle(command, default);

    private void AssertUnchanged()
    {
        Assert.Null(attendance.RevokedAt);
        Assert.Null(attendance.RevokedByAccountId);
        Assert.Null(attendance.RevokeReason);
        Assert.Empty(unit.Messages);
        Assert.Equal(0, events.Flushes);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AdminCanRevokeUntilTheLastTickAndNotifyTheAttendeeOnce()
    {
        clock.Now = endsAt.AddTicks(-1);
        var reason = new string('a', 500);

        Assert.True(await Revoke(request with { Reason = reason }));

        Assert.Equal(clock.Now, attendance.RevokedAt);
        Assert.Equal(actor.AccountId, attendance.RevokedByAccountId);
        Assert.Equal(reason, attendance.RevokeReason);
        var notice = JsonSerializer.Deserialize<CommunityLifecycleNotice>(Assert.Single(unit.Messages).Payload)!;
        Assert.Equal(recipient, Assert.Single(notice.AccountIds));
        Assert.Equal(1, events.Flushes);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OldTabCannotRevokeAReplacementCheckIn()
    {
        var stale = request with { AttendanceId = Guid.NewGuid() };
        var error = await Assert.ThrowsAsync<EventStateException>(() => Revoke(stale));
        Assert.Equal("CHECK_IN_REVOCATION_CONFLICT", error.Code);
        AssertUnchanged();
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task ClosingInstantIsExcluded()
    {
        clock.Now = endsAt;
        var error = await Assert.ThrowsAsync<EventStateException>(() => Revoke(request));
        Assert.Equal("CHECK_IN_REVOCATION_CONFLICT", error.Code);
        AssertUnchanged();
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task QrAttendanceCannotBeRevokedManually()
    {
        attendance.Method = AttendanceMethod.QR;
        attendance.CheckedInByAccountId = null;

        await Assert.ThrowsAsync<EventStateException>(() => Revoke(request));
        AssertUnchanged();
    }
}
