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

// FN-049-03 Manual check-in and attendance list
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

    [Fact, UnitCase("FN-049-03", "UTCID05", "N", Pre = "Valid stored state", Input = "GetMyAttendance: returns Own Attendance",
        Return = "Returns Own Attendance", Exception = "None")]
    public async Task FN049_03_UTCID05_ReturnsOwnAttendance()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        var a = AttendanceRules.Create(e, r, clock.Now, AttendanceMethod.QR);

        await store.InsertAttendanceAsync(a, default);
        var result = await Read(new(TestData.Tenant, e.EventId));

        Assert.Equal(a.AttendanceId, result!.AttendanceId);
    }

    [Fact, UnitCase("FN-049-03", "UTCID06", "A", Pre = "Valid stored state", Input = "GetMyAttendance: rejects Other Company",
        Return = "No result; mutation is rejected", Exception = "ForbiddenException")]
    public async Task FN049_03_UTCID06_RejectsOtherCompany()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        r.CompanyId = Guid.NewGuid();

        await Assert.ThrowsAsync<ForbiddenException>(() => Read(new(TestData.Tenant, e.EventId)));
    }
}
