using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetMyAttendance;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Queries;

// FN-049-03 Manual check-in and viewing the attendance list
public sealed class GetMyAttendanceTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    public GetMyAttendanceTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<AttendanceDto?> Read(GetMyAttendanceQuery request, CancellationToken ct = default) =>
        new GetMyAttendanceQueryHandler(events, events, store, actor).Handle(request, ct);

    [Fact, UnitCase("FN-049-03", "UTCID04", "A", Pre = "Registration belongs to another company", Input = "Business reads its own attendance for the event",
        Return = "Nothing returned", Exception = "ForbiddenException")]
    public async Task FN049_03_UTCID04_RejectsOtherCompany()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        r.CompanyId = Guid.NewGuid();

        await Assert.ThrowsAsync<ForbiddenException>(() => Read(new(TestData.Tenant, e.EventId)));
    }
}
