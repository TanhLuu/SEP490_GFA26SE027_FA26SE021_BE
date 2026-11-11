using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Application.Features.Reports.Queries.GetReport;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Reports.Queries;

// FN-059-01 View reports by type and filter
public sealed class GetReportTests
{
    private static Task<ReportResult> Get(string code, PeriodFilter period, TestActor? actor = null) =>
        new GetReportQueryHandler(actor ?? new TestActor(), new FakeReportStore()).Handle(new GetReportQuery(TestData.Tenant, code, period), default);

    [Fact, UnitCase("FN-059-01", "UTCID01", "N", Pre = "Association admin with report access", Input = "MEMBERSHIP report, 30-day period", Return = "Report rows for the period")]
    public async Task FN059_01_UTCID01_ReturnsReport() => Assert.Single((await Get("MEMBERSHIP", TestData.Month)).Current);

}
