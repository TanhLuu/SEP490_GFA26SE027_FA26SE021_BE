using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.CheckIn;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Commands;

// FN-049-02 Scan QR and view own attendance
public sealed class RecordAttendanceTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public RecordAttendanceTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<CheckInReceipt> Record(RecordAttendanceCommand request, CancellationToken ct = default) =>
        new RecordAttendanceCommandHandler(store).Handle(request, ct);

    [Fact, UnitCase("FN-049-02", "UTCID01", "N", Pre = "Event started; confirmed registration", Input = "Record QR attendance twice",
        Return = "First call accepted; second returns Duplicate with the same check-in time; one attendance row", Exception = "None")]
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

    [Fact, UnitCase("FN-049-02", "UTCID04", "B", Pre = "Event OPEN; confirmed registration", Input = "Record attendance one tick before the start time",
        Return = "No attendance recorded", Exception = "EventStateException (event not started)")]
    public async Task FN049_02_UTCID04_RejectsBeforeEventStarts()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        await Assert.ThrowsAsync<EventStateException>(() => Record(new(e, r, AttendanceMethod.QR, null, e.StartsAt.AddTicks(-1))));
        Assert.Empty(store.Attendance);
    }
}
