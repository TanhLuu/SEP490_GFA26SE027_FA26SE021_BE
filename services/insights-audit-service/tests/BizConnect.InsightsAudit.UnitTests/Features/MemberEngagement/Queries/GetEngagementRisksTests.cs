using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries;

// FN-058-01 View member engagement
public sealed class GetEngagementRisksTests
{
    private static Task<Application.Features.MemberEngagement.EngagementDashboardPage> Get(TestActor actor, int page = 1) =>
        new GetEngagementRisksQueryHandler(actor, new FakeRiskStore()).Handle(new GetEngagementRisksQuery(TestData.Tenant, page, 20), default);

    [Fact, UnitCase("FN-058-01", "UTCID01", "N", Pre = "Association admin with report access", Input = "page 1, size 20", Return = "Engagement page of the association")]
    public async Task FN058_01_UTCID01_AdminSeesEngagementPage() => Assert.Equal(1, (await Get(new TestActor())).Page);

    [Fact, UnitCase("FN-058-01", "UTCID02", "A", Pre = "Super Admin (platform role)", Input = "association id", Return = "Refused: member support is the association's job",
        Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN058_01_UTCID02_SuperAdminCannotOpenMemberSupport()
    {
        var actor = TestActor.SuperAdmin();
        actor.Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" };
        return Expect.Failure(() => Get(actor), 403, "FORBIDDEN");
    }

    [Fact, UnitCase("FN-058-01", "UTCID03", "B", Pre = "Association admin", Input = "page 0", Return = "Rejected", Exception = "InsightsFailure 400 INVALID_FILTER")]
    public Task FN058_01_UTCID03_InvalidPageIsRejected() => Expect.Failure(() => Get(new TestActor(), page: 0), 400, "INVALID_FILTER");
}
