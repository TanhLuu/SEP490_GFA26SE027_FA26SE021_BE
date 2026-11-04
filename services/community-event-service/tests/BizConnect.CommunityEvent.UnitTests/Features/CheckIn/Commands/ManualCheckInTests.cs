using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.ManualCheckIn;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Commands;

// FN-049-03 Manual check-in and attendance list
public sealed class ManualCheckInTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    public ManualCheckInTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<CheckInReceipt> Execute(ManualCheckInCommand request, CancellationToken ct = default) =>
        new ManualCheckInCommandHandler(events, requests, actor, clock, access, events, unit).Handle(request, ct);

    [Fact, UnitCase("FN-049-03", "UTCID01", "N", Pre = "Valid stored state", Input = "ManualCheckIn: passes Staff Identity To Attendance Boundary",
        Return = "Passes Staff Identity To Attendance Boundary", Exception = "None")]
    public async Task FN049_03_UTCID01_PassesStaffIdentityToAttendanceBoundary()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        var result = await Execute(new(TestData.Tenant, e.EventId, r.RegistrationId));

        Assert.True(result.Accepted);
        var q = Assert.Single(requests.Calls.OfType<RecordAttendanceCommand>());

        Assert.Equal(AttendanceMethod.MANUAL, q.Method);
        Assert.Equal(TestData.Account, q.Staff);
        Assert.Equal(1, events.Flushes);
        Assert.Single(access.Calls);
    }

    [Fact, UnitCase("FN-049-03", "UTCID02", "A", Pre = "Valid stored state", Input = "ManualCheckIn: rejects Staff Without Permission",
        Return = "No result; mutation is rejected", Exception = "ForbiddenException")]
    public async Task FN049_03_UTCID02_RejectsStaffWithoutPermission()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Execute(new(TestData.Tenant, e.EventId, r.RegistrationId)));
        Assert.Empty(requests.Calls);
        Assert.Equal(0, events.Flushes);
    }

    [Fact, UnitCase("FN-049-03", "UTCID07", "A", Pre = "Open event with one registration", Input = "ManualCheckIn for an unknown registration id",
        Return = "No attendance recorded; nothing flushed", Exception = "NotFoundException")]
    public async Task FN049_03_UTCID07_UnknownRegistrationIsNotFound()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        await Assert.ThrowsAsync<NotFoundException>(() => Execute(new(TestData.Tenant, e.EventId, Guid.NewGuid())));
        Assert.Empty(requests.Calls.OfType<RecordAttendanceCommand>());
        Assert.Equal(0, events.Flushes);
    }

    [Fact, UnitCase("FN-049-03", "UTCID08", "A", Pre = "Registration exists under another event", Input = "ManualCheckIn for an unknown event id",
        Return = "No attendance recorded", Exception = "NotFoundException")]
    public async Task FN049_03_UTCID08_UnknownEventIsNotFound()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);

        await Assert.ThrowsAsync<NotFoundException>(() => Execute(new(TestData.Tenant, Guid.NewGuid(), r.RegistrationId)));
        Assert.Empty(requests.Calls);
    }
}
