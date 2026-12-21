using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Commands.RecordAttendance;

/// <summary>Confirmed participants may check in once during the attendance window.</summary>
[Trait("Scope", "Core")]
public sealed class RecordAttendanceCommandHandlerTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestClock clock = new();
    public RecordAttendanceCommandHandlerTests() => store = new(events);

    private Task<CheckInReceipt> Record(RecordAttendanceCommand request, CancellationToken ct = default) =>
        new RecordAttendanceCommandHandler(store).Handle(request, ct);

    [Trait("Type", "N")]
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

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsBeforeEventStarts()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        await Assert.ThrowsAsync<EventStateException>(() => Record(new(e, r, AttendanceMethod.QR, null, e.StartsAt.AddTicks(-1))));
        Assert.Empty(store.Attendance);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RevokedManualEntryDoesNotBlockANewQrCheckIn()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        var original = Domain.Rules.AttendanceRules.Create(e, r, e.StartsAt, AttendanceMethod.MANUAL, TestData.Account);
        original.Revoke(TestData.Account, e.StartsAt.AddMinutes(1), "Wrong attendee");
        store.Attendance.Add(original);

        var receipt = await Record(new(e, r, AttendanceMethod.QR, null, e.StartsAt.AddMinutes(2)));

        Assert.True(receipt.Accepted);
        Assert.False(receipt.Duplicate);
        Assert.Contains(original, store.Attendance);
        var active = Assert.Single(store.Attendance, row => row.RevokedAt is null);
        Assert.Equal(AttendanceMethod.QR, active.Method);
        Assert.NotEqual(original.AttendanceId, active.AttendanceId);
    }
}
