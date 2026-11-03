using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.CheckIn;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Commands;

// FN-049-02 Scan QR to check in
public sealed class RecordAttendanceTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public RecordAttendanceTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<CheckInReceipt> Record(RecordAttendanceCommand request, CancellationToken ct = default) =>
        new RecordAttendanceCommandHandler(store).Handle(request, ct);

    [Fact, UnitCase("FN-049-02", "UTCID01", "N", Pre = "Valid stored state", Input = "RecordAttendance: records Confirmed Attendance Once",
        Return = "Records Confirmed Attendance Once", Exception = "None")]
    public async Task FN049_02_UTCID01_RecordsConfirmedAttendanceOnce()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        var h = new RecordAttendanceCommandHandler(store);
        var request = new RecordAttendanceCommand(e, r, AttendanceMethod.QR, null, clock.Now);

        var first = await h.Handle(request, default);
        var second = await h.Handle(request, default);

        Assert.True(first.Accepted);
        Assert.False(first.Duplicate);
        Assert.True(second.Duplicate);
        Assert.Equal(first.CheckedInAt, second.CheckedInAt);
        Assert.Single(store.Attendance);
    }

    [Fact, UnitCase("FN-049-02", "UTCID02", "A", Pre = "Valid stored state", Input = "RecordAttendance: rejects Unconfirmed Registration",
        Return = "No result; mutation is rejected", Exception = "EventStateException")]
    public async Task FN049_02_UTCID02_RejectsUnconfirmedRegistration()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        r.Status = EventRegistrationStatus.PENDING_PAYMENT;

        await Assert.ThrowsAsync<EventStateException>(() => Record(new(e, r, AttendanceMethod.QR, null, clock.Now)));
        Assert.Empty(store.Attendance);
    }

    [Fact, UnitCase("FN-049-02", "UTCID03", "B", Pre = "Valid stored state", Input = "RecordAttendance: rejects Before Event Starts",
        Return = "No result; mutation is rejected", Exception = "EventStateException")]
    public async Task FN049_02_UTCID03_RejectsBeforeEventStarts()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        await Assert.ThrowsAsync<EventStateException>(() => Record(new(e, r, AttendanceMethod.QR, null, e.StartsAt.AddTicks(-1))));
        Assert.Empty(store.Attendance);
    }
}
