using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.VenueCheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Commands.VenueCheckIn;

/// <summary>QR check-in requires the participant's own registration and a valid rotating code.</summary>
[Trait("Scope", "Core")]
public sealed class VenueCheckInCommandHandlerTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    private readonly VenueKey key = new();
    public VenueCheckInCommandHandlerTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<CheckInReceipt> Execute(VenueCheckInCommand request, CancellationToken ct = default) =>
        new VenueCheckInCommandHandler(events, requests, actor, key, clock, events, unit).Handle(request, ct);

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsPreviousCodeAtRotation()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        events.SeedRegistration(e);
        var code = VenueCodes.Issue(key.Key!, TestData.Tenant, e.EventId, e.StartsAt);
        clock.Now = DateTimeOffset.FromUnixTimeSeconds((VenueCodes.Window(e.StartsAt) + 1) * VenueCodes.WindowSeconds);
        Assert.Equal(clock.Now, code.ExpiresAt);
        Assert.True(VenueCodes.Verify(key.Key!, code.Code, TestData.Tenant, e.EventId, clock.Now.AddTicks(-1)));
        var error = await Assert.ThrowsAsync<ForbiddenException>(() => Execute(new(TestData.Tenant, e.EventId, new(code.Code))));
        Assert.Equal("EVENT_INVALID_VENUE_CODE", error.Code);
        Assert.Empty(requests.Calls.OfType<RecordAttendanceCommand>());
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ChecksInAPublicEventSeatTakenBeforeTheMembershipEnded()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        Assert.Equal(ContentVisibility.PUBLIC, e.Visibility);
        events.SeedRegistration(e);
        requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, false));
        clock.Now = e.StartsAt;
        var code = VenueCodes.Issue(key.Key!, TestData.Tenant, e.EventId, clock.Now);

        var result = await Execute(new(TestData.Tenant, e.EventId, new(code.Code)));

        Assert.True(result.Accepted);
        Assert.Single(requests.Calls.OfType<RecordAttendanceCommand>());
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ChecksOwnRegistrationWithValidVenueCode()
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

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsOtherCompanyRegistration()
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
