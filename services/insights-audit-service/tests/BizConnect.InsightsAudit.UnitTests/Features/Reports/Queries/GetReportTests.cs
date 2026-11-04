using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Application.Features.Reports.Queries.GetReport;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Reports.Queries;

// FN-059-01 View report by type and filter
public sealed class GetReportTests
{
    private static Task<ReportResult> Get(string code, PeriodFilter period, TestActor? actor = null) =>
        new GetReportQueryHandler(actor ?? new TestActor(), new FakeReportStore()).Handle(new GetReportQuery(TestData.Tenant, code, period), default);

    [Fact, UnitCase("FN-059-01", "UTCID01", "N", Pre = "Association admin with report access", Input = "MEMBERSHIP report, 30-day period", Return = "Report rows for the period")]
    public async Task FN059_01_UTCID01_ReturnsReport() => Assert.Single((await Get("MEMBERSHIP", TestData.Month)).Current);

    [Fact, UnitCase("FN-059-01", "UTCID02", "A", Pre = "Admin without financial permission", Input = "PAYMENT report", Return = "Refused",
        Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN059_01_UTCID02_PaymentReportNeedsFinancialPermission() => Expect.Failure(() => Get("PAYMENT", TestData.Month), 403, "FORBIDDEN");

    [Fact, UnitCase("FN-059-01", "UTCID03", "B", Pre = "None", Input = "period of 367 days (maximum 366)", Return = "Rejected",
        Exception = "InsightsFailure 400 INVALID_FILTER")]
    public Task FN059_01_UTCID03_PeriodLongerThanAYearIsRejected() =>
        Expect.Failure(() => Get("MEMBERSHIP", new PeriodFilter(TestData.T0, TestData.T0.AddDays(367))), 400, "INVALID_FILTER");

    [Fact, UnitCase("FN-059-01", "UTCID04", "A", Pre = "Association admin with report access", Input = "report family 'SALES' (not offered)", Return = "Rejected", Exception = "InsightsFailure 400 REPORT_NOT_SUPPORTED")]
    public Task FN059_01_UTCID04_UnknownReportIsRejected() => Expect.Failure(() => Get("SALES", TestData.Month), 400, "REPORT_NOT_SUPPORTED");

    [Fact, UnitCase("FN-059-01", "UTCID05", "B", Pre = "Association admin with report access", Input = "MEMBERSHIP report over exactly 366 days (the maximum)", Return = "Report rows for the period")]
    public async Task FN059_01_UTCID05_LongestPeriodIsAllowed() =>
        Assert.Single((await Get("MEMBERSHIP", new PeriodFilter(TestData.T0, TestData.T0.AddDays(366)))).Current);
}
