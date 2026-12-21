using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Application.Features.Reports.Queries.GetReport;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Reports.Queries.GetReport;

/// <summary>
/// An association report is read only with the permission of its family: payment reports need the financial
/// permission instead of report read. Only known families and valid UTC periods reach the store.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetReportQueryHandlerTests
{
    private readonly FakeReportStore _store = new();

    private Task<ReportResult> Get(TestActor actor, string code, PeriodFilter? period = null) =>
        new GetReportQueryHandler(actor, _store).Handle(new GetReportQuery(TestData.Tenant, code, period ?? TestData.Month), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task AdministratorReadsAReportOfOwnAssociation()
    {
        var report = await Get(new TestActor(), "MEMBERSHIP");

        Assert.Equal(("MEMBERSHIP", TestData.Tenant, "OBSERVED_DATA"), (report.Code, report.TenantId, report.Availability));
        Assert.Equal((TestData.Tenant, "MEMBERSHIP"), Assert.Single(_store.Reads));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AdministratorOfAnotherAssociationIsRefused()
    {
        await Expect.Failure(() => Get(new TestActor { TenantId = Guid.NewGuid() }, "MEMBERSHIP"), 403, "FORBIDDEN");

        Assert.Empty(_store.Reads);
    }

    [Trait("Type", "A")]
    [Theory]
    // A metric code is not a report family, and family codes are exact.
    [InlineData("INVOICE_PAID")]
    [InlineData("membership")]
    public async Task UnknownReportIsRejected(string code)
    {
        await Expect.Failure(() => Get(new TestActor(), code), 400, "REPORT_NOT_SUPPORTED");

        Assert.Empty(_store.Reads);
    }
}
