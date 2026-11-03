using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetCheckInRegistrations;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Queries;

// FN-049-03 Manual check-in and attendance list
public sealed class GetCheckInRegistrationsTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public GetCheckInRegistrationsTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    [Fact, UnitCase("FN-049-03", "UTCID03", "N", Pre = "Valid stored state", Input = "GetCheckInRegistrations: enriches Check In Register",
        Return = "Enriches Check In Register", Exception = "None")]
    public async Task FN049_03_UTCID03_EnrichesCheckInRegister()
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
