using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.SyncOfflineCheckIn;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Commands;

// FN-049-02 Scan QR to check in
public sealed class SyncOfflineCheckInTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public SyncOfflineCheckInTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<OfflineReceipt> Execute(SyncOfflineCheckInCommand request, CancellationToken ct = default) =>
        new SyncOfflineCheckInCommandHandler(events, requests, store, clock, access, events, unit).Handle(request, ct);

    [Fact, UnitCase("FN-049-02", "UTCID04", "N", Pre = "Valid stored state", Input = "SyncOfflineCheckIn: replays Same Offline Operation Without Recording Again",
        Return = "Replays Same Offline Operation Without Recording Again", Exception = "None")]
    public async Task FN049_02_UTCID04_ReplaysSameOfflineOperationWithoutRecordingAgain()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        var h = new SyncOfflineCheckInCommandHandler(events, requests, store, clock, access, events, unit);
        var request = new SyncOfflineCheckInCommand(TestData.Tenant, e.EventId, new(Guid.NewGuid(), r.RegistrationId, "device", clock.Now));

        var first = await h.Handle(request, default);
        var second = await h.Handle(request, default);

        Assert.Equal("ACCEPTED", first.Result);
        Assert.Equal(first, second);
        Assert.Single(store.Operations);
        Assert.Single(requests.Calls.OfType<RecordAttendanceCommand>());
    }

    [Fact, UnitCase("FN-049-02", "UTCID05", "A", Pre = "Valid stored state", Input = "SyncOfflineCheckIn: rejects Rebound Operation Id",
        Return = "No result; mutation is rejected", Exception = "ConflictException")]
    public async Task FN049_02_UTCID05_RejectsReboundOperationId()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        var h = new SyncOfflineCheckInCommandHandler(events, requests, store, clock, access, events, unit);
        var op = new OfflineRequest(Guid.NewGuid(), r.RegistrationId, "device", clock.Now);

        await h.Handle(new(TestData.Tenant, e.EventId, op), default);

        await Assert.ThrowsAsync<ConflictException>(() => h.Handle(new(TestData.Tenant, e.EventId, op with { DeviceId = "different" }), default));
        Assert.Single(store.Operations);
        Assert.Single(requests.Calls.OfType<RecordAttendanceCommand>());
    }

    [Fact, UnitCase("FN-049-02", "UTCID06", "A", Pre = "Valid stored state", Input = "SyncOfflineCheckIn: rejects Registration Outside Tenant",
        Return = "No result; mutation is rejected", Exception = "NotFoundException")]
    public async Task FN049_02_UTCID06_RejectsRegistrationOutsideTenant()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        await Assert.ThrowsAsync<NotFoundException>(() => Execute(new(TestData.Tenant, e.EventId, new(Guid.NewGuid(), Guid.NewGuid(), "device", clock.Now))));
        Assert.Empty(store.Operations);
        Assert.Empty(requests.Calls.OfType<RecordAttendanceCommand>());
    }
}
