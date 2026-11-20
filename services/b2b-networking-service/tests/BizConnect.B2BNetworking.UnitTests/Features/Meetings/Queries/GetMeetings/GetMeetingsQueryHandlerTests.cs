using BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeetings;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Queries.GetMeetings;

public sealed class GetMeetingsQueryHandlerTests
{
    private static readonly DateTimeOffset T0 = TestData.T0;
    private readonly Guid _a = Guid.NewGuid();

    private Task<Application.Features.Directory.PagedResult<Application.Features.Meetings.MeetingView>> List(GetMeetingsQuery query) =>
        new GetMeetingsQueryHandler(new MeetingStore(), TestActor.Owner(_a)).Handle(query, default);

    [Fact]
    public async Task ListsMeetings() => Assert.Equal(0, (await List(new GetMeetingsQuery(_a, "CONFIRMED", T0, T0.AddDays(7)))).TotalCount);
}
