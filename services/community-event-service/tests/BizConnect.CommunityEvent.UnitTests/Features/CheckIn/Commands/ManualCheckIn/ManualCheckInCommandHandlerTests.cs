using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.ManualCheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn.Commands.ManualCheckIn;

public sealed class ManualCheckInCommandHandlerTests
{
    private readonly EventStore events = new();
    private readonly CheckInStore store;
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    public ManualCheckInCommandHandlerTests() { store = new(events); requests.Returns(false); requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), false)); requests.Returns(new EventParticipantContext(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, true)); }

    private Task<CheckInReceipt> Execute(ManualCheckInCommand request, CancellationToken ct = default) =>
        new ManualCheckInCommandHandler(events, requests, actor, clock, access, events, unit).Handle(request, ct);

    [Fact]
    public async Task PassesStaffIdentityToAttendanceBoundary()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        var result = await Execute(new(TestData.Tenant, e.EventId, r.RegistrationId));

        Assert.True(result.Accepted);
        var q = Assert.Single(requests.Calls.OfType<RecordAttendanceCommand>());

        Assert.Equal(AttendanceMethod.MANUAL, q.Method);
        Assert.Equal(TestData.Account, q.Staff);
        Assert.Equal(1, events.Flushes);
        Assert.Single(access.Calls);
        // The company did not scan the code itself, so it is told it was checked in.
        var notice = Assert.Single(unit.Messages);
        var sent = System.Text.Json.JsonSerializer.Deserialize<BizConnect.CommunityEvent.Application.IntegrationEvents.CommunityLifecycleNotice>(notice.Payload)!;
        Assert.Equal(("EVENT_REGISTRATION_UPDATED", r.AccountId), (sent.TopicCode, Assert.Single(sent.AccountIds)));
        Assert.Contains("Hiệp hội đã điểm danh doanh nghiệp", sent.Title);
    }

    [Fact]
    public async Task ARepeatedCheckInSendsNoSecondNotice()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        var r = events.SeedRegistration(e);
        clock.Now = e.StartsAt;
        requests.Returns(new CheckInReceipt(true, TestData.Now.AddHours(2), true));

        await Execute(new(TestData.Tenant, e.EventId, r.RegistrationId));

        Assert.Empty(unit.Messages);
    }

    [Fact]
    public async Task UnknownRegistrationIsNotFound()
    {
        var e = events.SeedEvent(EventStatus.OPEN);
        events.SeedRegistration(e);
        clock.Now = e.StartsAt;

        await Assert.ThrowsAsync<NotFoundException>(() => Execute(new(TestData.Tenant, e.EventId, Guid.NewGuid())));
        Assert.Empty(requests.Calls.OfType<RecordAttendanceCommand>());
        Assert.Equal(0, events.Flushes);
    }
}
