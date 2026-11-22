using BizConnect.B2BNetworking.Application.Features.Insights;
using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetEngagementSignals;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Insights.Queries.GetEngagementSignals;

public sealed class GetEngagementSignalsQueryHandlerTests
{
    private sealed class Reader : IEngagementSignalReader
    {
        public GetEngagementSignalsQuery? Asked;
        public Task<EngagementSignals> ReadAsync(GetEngagementSignalsQuery request, CancellationToken ct)
        {
            Asked = request;
            return Task.FromResult(new EngagementSignals(request.Tenant, request.Company, request.Start, request.End, TestData.T0,
                new Dictionary<string, decimal> { ["CONNECTIONS_ACCEPTED"] = 3 }));
        }
    }

    [Fact]
    public async Task ReturnsCompanySignalsForWindow()
    {
        var reader = new Reader();
        var query = new GetEngagementSignalsQuery(Guid.NewGuid(), Guid.NewGuid(), TestData.T0.AddDays(-90), TestData.T0);

        var signals = await new GetEngagementSignalsQueryHandler(reader).Handle(query, default);

        Assert.Equal(3, signals.Signals["CONNECTIONS_ACCEPTED"]);
        Assert.Same(query, reader.Asked);
    }
}
