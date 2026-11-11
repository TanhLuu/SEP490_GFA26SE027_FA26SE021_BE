using BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeetings;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Queries;

// FN-040-04 View meeting list and history
public sealed class GetMeetingsTests
{
    private static readonly DateTimeOffset T0 = TestData.T0;
    private readonly Guid _a = Guid.NewGuid();

    private Task<Application.Features.Directory.PagedResult<Application.Features.Meetings.MeetingView>> List(GetMeetingsQuery query) =>
        new GetMeetingsQueryHandler(new MeetingStore(), TestActor.Owner(_a)).Handle(query, default);

    [Fact, UnitCase("FN-040-04", "UTCID01", "N", Pre = "Owner of A", Input = "CONFIRMED meetings in the next 7 days", Return = "Meeting list returned")]
    public async Task FN040_04_UTCID01_ListsMeetings() => Assert.Equal(0, (await List(new GetMeetingsQuery(_a, "CONFIRMED", T0, T0.AddDays(7)))).TotalCount);

}
