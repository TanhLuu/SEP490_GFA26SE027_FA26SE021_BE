using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeetingHistory;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Queries.GetMeetingHistory;

public sealed class GetMeetingHistoryQueryHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<PagedResult<MeetingHistoryView>> History(Guid meeting, Guid? company = null) =>
        new GetMeetingHistoryQueryHandler(_w.Meetings, _w.Actor).Handle(new(company ?? _w.A, meeting), default);

    [Fact]
    public async Task ParticipantReadsHistory()
    {
        var meeting = MeetingRules.Create(_w.Connection(ConnectionStatus.CONNECTED).ConnectionId, _w.Actor.AccountId!.Value, "Họp giao thương", null,
            "ONLINE", null, "https://meet.com/xyz", TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), TestData.T0);
        _w.Meetings.Meetings.Add(meeting);

        Assert.Equal(1, (await History(meeting.MeetingId)).Page);
    }

    [Fact]
    public Task UnknownMeetingIsNotFound() => Expect.Failure(() => History(Guid.NewGuid()), "MEETING_NOT_FOUND");

    [Fact]
    public Task OtherCompanyIsRefused() => Expect.Failure(() => History(Guid.NewGuid(), _w.B), "BUSINESS_NEED_OWNER_REQUIRED");

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 101)]
    public Task InvalidPageIsRejected(int page, int size) => Expect.Failure(
        () => new GetMeetingHistoryQueryHandler(_w.Meetings, _w.Actor).Handle(new(_w.A, Guid.NewGuid(), page, size), default),
        "INVALID_PAGINATION");
}
