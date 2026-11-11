using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetEventAttendance;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Queries;

// FN-049-03 Manual check-in and viewing the attendance list
public sealed class GetEventAttendanceTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public GetEventAttendanceTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    [Fact, UnitCase("FN-049-03", "UTCID03", "N", Pre = "Event has one MANUAL attendance", Input = "Staff list attendance filtered by MANUAL",
        Return = "Only MANUAL attendance returned; permission checked once", Exception = "None")]
    public async Task FN049_03_UTCID03_FiltersAttendanceByMethod()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        await store.InsertAttendanceAsync(AttendanceRules.Create(e, r, clock.Now, AttendanceMethod.MANUAL, TestData.Account), default);
        var result = await new GetEventAttendanceQueryHandler(events, store, access).Handle(new(TestData.Tenant, e.EventId, new(), "MANUAL"), default);

        Assert.Equal(AttendanceMethod.MANUAL, Assert.Single(result.Items).Method);
        Assert.Single(access.Calls);
    }
}
