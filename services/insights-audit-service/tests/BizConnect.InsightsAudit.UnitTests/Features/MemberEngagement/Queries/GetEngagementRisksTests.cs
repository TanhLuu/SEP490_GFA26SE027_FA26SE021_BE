using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries;

// FN-058-01 View member participation status
public sealed class GetEngagementRisksTests
{
    private static Task<Application.Features.MemberEngagement.EngagementDashboardPage> Get(TestActor actor, int page = 1) =>
        new GetEngagementRisksQueryHandler(actor, new FakeRiskStore(), new FakeMembers()).Handle(new GetEngagementRisksQuery(TestData.Tenant, page, 20), default);

    private static Task<Application.Features.MemberEngagement.EngagementDashboardPage> Page(TestActor actor, int size) =>
        new GetEngagementRisksQueryHandler(actor, new FakeRiskStore(), new FakeMembers()).Handle(new GetEngagementRisksQuery(TestData.Tenant, 1, size), default);

    [Fact, UnitCase("FN-058-01", "UTCID03", "A", Pre = "Admin of another association", Input = "this association's engagement", Return = "Refused", Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN058_01_UTCID03_OtherAssociationIsRefused() => Expect.Failure(() => Get(new TestActor { TenantId = Guid.NewGuid() }), 403, "FORBIDDEN");

}
