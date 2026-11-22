using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeeting;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Queries.GetMeeting;

public sealed class GetMeetingQueryHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<MeetingDetailView> Get(Guid meeting, Guid? company = null) =>
        new GetMeetingQueryHandler(_w.Meetings, _w.Actor).Handle(new(company ?? _w.A, meeting), default);

    [Fact]
    public async Task ParticipantReadsMeeting()
    {
        var meeting = MeetingRules.Create(_w.Connection(ConnectionStatus.CONNECTED).ConnectionId, _w.Actor.AccountId!.Value, "Họp giao thương", null,
            "ONLINE", null, "https://meet.com/xyz", TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), TestData.T0);
        _w.Meetings.Meetings.Add(meeting);

        Assert.Equal("Họp giao thương", (await Get(meeting.MeetingId)).Meeting.Title);
    }

    [Fact]
    public Task UnknownMeetingIsNotFound() => Expect.Failure(() => Get(Guid.NewGuid()), "MEETING_NOT_FOUND");

    [Fact]
    public Task OtherCompanyIsRefused() => Expect.Failure(() => Get(Guid.NewGuid(), _w.B), "BUSINESS_NEED_OWNER_REQUIRED");
}
