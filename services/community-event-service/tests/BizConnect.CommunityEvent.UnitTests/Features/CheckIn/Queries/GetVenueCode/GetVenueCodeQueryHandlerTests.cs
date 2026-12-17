using BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetVenueCode;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Queries.GetVenueCode;

public sealed class GetVenueCodeQueryHandlerTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    private readonly VenueKey key = new();
    public GetVenueCodeQueryHandlerTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<VenueCodeDto> Read(GetVenueCodeQuery request, CancellationToken ct = default) =>
        new GetVenueCodeQueryHandler(events, key, clock, access).Handle(request, ct);

    [Fact]
    public async Task RejectsBeforeStartAndAtEnd()
    {
        var e = events.SeedEvent(EventStatus.CLOSED);
        clock.Now = e.StartsAt.AddTicks(-1);
        await Assert.ThrowsAsync<EventStateException>(() => Read(new(TestData.Tenant, e.EventId)));
        clock.Now = e.EndsAt;
        await Assert.ThrowsAsync<EventStateException>(() => Read(new(TestData.Tenant, e.EventId)));
    }

    [Fact]
    public async Task IssuesRotatingCodeForStaff()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        var result = await Read(new(TestData.Tenant, e.EventId));

        Assert.True(VenueCodes.Verify(key.Key!, result.Code, TestData.Tenant, e.EventId, clock.Now));
        Assert.InRange(result.RefreshAfterSeconds, 1, 30);
        Assert.Single(access.Calls);
    }

    [Fact]
    public async Task RejectsMissingSigningKey()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        key.Key = null;

        await Assert.ThrowsAsync<EventStateException>(() => Read(new(TestData.Tenant, e.EventId)));
    }
}
