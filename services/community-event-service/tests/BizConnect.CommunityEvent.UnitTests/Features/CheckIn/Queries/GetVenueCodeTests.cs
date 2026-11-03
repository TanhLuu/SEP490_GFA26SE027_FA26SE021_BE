using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetVenueCode;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Queries;

// FN-049-01 Display rotating venue QR code
public sealed class GetVenueCodeTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    private readonly VenueKey key = new();
    public GetVenueCodeTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<VenueCodeDto> Read(GetVenueCodeQuery request, CancellationToken ct = default) =>
        new GetVenueCodeQueryHandler(events, key, clock, access).Handle(request, ct);

    [Fact, UnitCase("FN-049-01", "UTCID01", "N", Pre = "Valid stored state", Input = "GetVenueCode: issues Rotating Code For Staff",
        Return = "Issues Rotating Code For Staff", Exception = "None")]
    public async Task FN049_01_UTCID01_IssuesRotatingCodeForStaff()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        var result = await Read(new(TestData.Tenant, e.EventId));

        Assert.True(VenueCodes.Verify(key.Key!, result.Code, TestData.Tenant, e.EventId, clock.Now));
        Assert.InRange(result.RefreshAfterSeconds, 1, 30);
        Assert.Single(access.Calls);
    }

    [Fact, UnitCase("FN-049-01", "UTCID02", "A", Pre = "Valid stored state", Input = "GetVenueCode: rejects Missing Signing Key",
        Return = "No result; mutation is rejected", Exception = "EventStateException")]
    public async Task FN049_01_UTCID02_RejectsMissingSigningKey()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        key.Key = null;

        await Assert.ThrowsAsync<EventStateException>(() => Read(new(TestData.Tenant, e.EventId)));
    }
}
