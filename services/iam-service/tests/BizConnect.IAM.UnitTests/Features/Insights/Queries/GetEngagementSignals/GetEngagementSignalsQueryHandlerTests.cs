using BizConnect.IAM.Application.Features.Insights;
using BizConnect.IAM.Application.Features.Insights.Queries.GetEngagementSignals;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Insights.Queries.GetEngagementSignals;

public sealed class GetEngagementSignalsQueryHandlerTests
{
    private sealed class Signals : IEngagementSignalReader
    {
        public GetEngagementSignalsQuery? Asked { get; private set; }
        public Task<EngagementSignals> ReadAsync(GetEngagementSignalsQuery request, CancellationToken ct)
        {
            Asked = request;
            return Task.FromResult(new EngagementSignals(request.Tenant, request.Company, request.Start, request.End, FixedClock.T0,
                new Dictionary<string, decimal> { ["LOGIN_DAYS"] = 4 }));
        }
    }

    [Fact]
    public async Task ReadsSignalsForRequestedCompanyAndWindow()
    {
        var reader = new Signals();
        var query = new GetEngagementSignalsQuery(Guid.NewGuid(), Guid.NewGuid(), FixedClock.T0.AddDays(-30), FixedClock.T0);

        var result = await new GetEngagementSignalsQueryHandler(reader).Handle(query, default);

        Assert.Equal(query, reader.Asked);
        Assert.Equal(4, result.Signals["LOGIN_DAYS"]);
    }
}
