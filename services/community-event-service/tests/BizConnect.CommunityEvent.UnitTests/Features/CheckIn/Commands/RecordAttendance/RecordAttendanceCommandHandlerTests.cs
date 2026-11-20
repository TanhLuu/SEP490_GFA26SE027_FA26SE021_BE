using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Commands.RecordAttendance;

public sealed class RecordAttendanceCommandHandlerTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public RecordAttendanceCommandHandlerTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<CheckInReceipt> Record(RecordAttendanceCommand request, CancellationToken ct = default) =>
        new RecordAttendanceCommandHandler(store).Handle(request, ct);

    [Fact]
    public async Task RecordsConfirmedAttendanceOnce()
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

    [Fact]
    public async Task RejectsBeforeEventStarts()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        await Assert.ThrowsAsync<EventStateException>(() => Record(new(e, r, AttendanceMethod.QR, null, e.StartsAt.AddTicks(-1))));
        Assert.Empty(store.Attendance);
    }
}
