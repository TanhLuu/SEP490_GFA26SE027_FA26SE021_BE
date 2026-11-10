using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries;

// FN-058-01 View member engagement
public sealed class GetEngagementRisksTests
{
    private static Task<Application.Features.MemberEngagement.EngagementDashboardPage> Get(TestActor actor, int page = 1) =>
        new GetEngagementRisksQueryHandler(actor, new FakeRiskStore(), new FakeMembers()).Handle(new GetEngagementRisksQuery(TestData.Tenant, page, 20), default);

    [Fact, UnitCase("FN-058-01", "UTCID01", "N", Pre = "Association admin with report access and a current member roster", Input = "page 1, size 20", Return = "Engagement page uses the current member roster")]
    public async Task FN058_01_UTCID01_AdminSeesEngagementPage()
    {
        var members = new FakeMembers();
        var store = new FakeRiskStore();
        var page = await new GetEngagementRisksQueryHandler(new TestActor(), store, members)
            .Handle(new GetEngagementRisksQuery(TestData.Tenant, 1, 20), default);
        Assert.Equal(1, page.Page);
        Assert.Same(members.Members, store.Roster);
    }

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

    private static Task<Application.Features.MemberEngagement.EngagementDashboardPage> Page(TestActor actor, int size) =>
        new GetEngagementRisksQueryHandler(actor, new FakeRiskStore(), new FakeMembers()).Handle(new GetEngagementRisksQuery(TestData.Tenant, 1, size), default);

    [Fact, UnitCase("FN-058-01", "UTCID04", "N", Pre = "Custom-role staff of the association with report access", Input = "page 1, size 20", Return = "Engagement page of the association")]
    public async Task FN058_01_UTCID04_CustomRoleWithReportAccessSeesPage() =>
        Assert.Equal(1, (await Get(new TestActor { Role = "CUSTOM", Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" } })).Page);

    [Fact, UnitCase("FN-058-01", "UTCID05", "A", Pre = "Admin of another association", Input = "this association's engagement", Return = "Refused", Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN058_01_UTCID05_OtherAssociationIsRefused() => Expect.Failure(() => Get(new TestActor { TenantId = Guid.NewGuid() }), 403, "FORBIDDEN");

    [Fact, UnitCase("FN-058-01", "UTCID06", "A", Pre = "Request without a signed-in account", Input = "engagement page", Return = "Refused", Exception = "InsightsFailure 401 UNAUTHORIZED")]
    public Task FN058_01_UTCID06_SignInIsRequired() => Expect.Failure(() => Get(new TestActor { AccountId = null }), 401, "UNAUTHORIZED");

    [Fact, UnitCase("FN-058-01", "UTCID07", "A", Pre = "Association admin without report access", Input = "engagement page", Return = "Refused", Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN058_01_UTCID07_ReportAccessIsRequired() =>
        Expect.Failure(() => Get(new TestActor { Permissions = new HashSet<string> { "INSIGHTS_EXPORT" } }), 403, "FORBIDDEN");

    [Fact, UnitCase("FN-058-01", "UTCID08", "B", Pre = "Association admin", Input = "page size 100 (the maximum)", Return = "Page of size 100")]
    public async Task FN058_01_UTCID08_MaximumPageSizeIsAllowed() => Assert.Equal(100, (await Page(new TestActor(), 100)).Size);

    [Fact, UnitCase("FN-058-01", "UTCID09", "B", Pre = "Association admin", Input = "page size 101", Return = "Rejected", Exception = "InsightsFailure 400 INVALID_FILTER")]
    public Task FN058_01_UTCID09_PageSizeOver100IsRejected() => Expect.Failure(() => Page(new TestActor(), 101), 400, "INVALID_FILTER");
}
