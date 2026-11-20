using BizConnect.InsightsAudit.Application.Features.Reports.Queries.GetReport;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Reports.Queries.GetReport;

public sealed class GetReportQueryHandlerTests
{
    private static Task<ReportResult> Get(string code, PeriodFilter period, TestActor? actor = null) =>
        new GetReportQueryHandler(actor ?? new TestActor(), new FakeReportStore()).Handle(new GetReportQuery(TestData.Tenant, code, period), default);

    [Fact]
    public async Task ReturnsReport() => Assert.Single((await Get("MEMBERSHIP", TestData.Month)).Current);
}
