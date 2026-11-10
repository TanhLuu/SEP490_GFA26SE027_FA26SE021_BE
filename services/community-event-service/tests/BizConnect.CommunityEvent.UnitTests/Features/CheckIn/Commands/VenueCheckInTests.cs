using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.VenueCheckIn;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Commands;

// FN-049-02 Scan QR to check in
public sealed class VenueCheckInTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    private readonly VenueKey key = new();
    public VenueCheckInTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<CheckInReceipt> Execute(VenueCheckInCommand request, CancellationToken ct = default) =>
        new VenueCheckInCommandHandler(events, requests, actor, key, clock, events, unit).Handle(request, ct);

    [Fact, UnitCase("FN-049-02", "UTCID04", "N", Pre = "Valid stored state", Input = "VenueCheckIn: checks Own Registration With Valid Venue Code",
        Return = "Checks Own Registration With Valid Venue Code", Exception = "None")]
    public async Task FN049_02_UTCID04_ChecksOwnRegistrationWithValidVenueCode()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        var code = VenueCodes.Issue(key.Key!, TestData.Tenant, e.EventId, clock.Now);

        var result = await Execute(new(TestData.Tenant, e.EventId, new(code.Code)));

        Assert.True(result.Accepted);
        var q = Assert.Single(requests.Calls.OfType<RecordAttendanceCommand>());

        Assert.Equal(r.RegistrationId, q.R.RegistrationId);
        Assert.Equal(AttendanceMethod.QR, q.Method);
        Assert.Null(q.Staff);
    }

    [Fact, UnitCase("FN-049-02", "UTCID05", "A", Pre = "Valid stored state", Input = "VenueCheckIn: rejects Code From Another Event",
        Return = "No result; mutation is rejected", Exception = "ForbiddenException")]
    public async Task FN049_02_UTCID05_RejectsCodeFromAnotherEvent()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        var code = VenueCodes.Issue(key.Key!, TestData.Tenant, Guid.NewGuid(), clock.Now);

        await Assert.ThrowsAsync<ForbiddenException>(() => Execute(new(TestData.Tenant, e.EventId, new(code.Code))));
        Assert.Empty(requests.Calls);
        Assert.Equal(0, events.Flushes);
    }

    [Fact, UnitCase("FN-049-02", "UTCID06", "A", Pre = "Valid stored state", Input = "VenueCheckIn: rejects Other Company Registration",
        Return = "No result; mutation is rejected", Exception = "ForbiddenException")]
    public async Task FN049_02_UTCID06_RejectsOtherCompanyRegistration()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        r.CompanyId = Guid.NewGuid();
        var code = VenueCodes.Issue(key.Key!, TestData.Tenant, e.EventId, clock.Now);

        await Assert.ThrowsAsync<ForbiddenException>(() => Execute(new(TestData.Tenant, e.EventId, new(code.Code))));
        Assert.Empty(requests.Calls.OfType<RecordAttendanceCommand>());
        Assert.Equal(0, events.Flushes);
    }
}
