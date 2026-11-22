using BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetCheckInRegistrations;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Queries.GetCheckInRegistrations;

public sealed class GetCheckInRegistrationsQueryHandlerTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public GetCheckInRegistrationsQueryHandlerTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    [Fact]
    public async Task EnrichesCheckInRegister()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        await store.InsertAttendanceAsync(AttendanceRules.Create(e, r, clock.Now, AttendanceMethod.QR), default);
        var result = await new GetCheckInRegistrationsQueryHandler(new ParticipantDirectory(), events, store, access).Handle(new(TestData.Tenant, e.EventId, new(), "CONFIRMED", true, null, null), default);
        var row = Assert.Single(result.Items);

        Assert.True(row.CheckedIn);
        Assert.Equal("Business", row.CompanyName);
        Assert.Equal("Owner", row.AccountName);
    }
}
