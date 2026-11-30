using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using MediatR;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries.GetEngagementRisks;

public sealed class GetEngagementRisksQueryHandlerTests
{
    private static Task<Application.Features.MemberEngagement.EngagementDashboardPage> Get(TestActor actor, int page = 1) =>
        new GetEngagementRisksQueryHandler(actor, new FakeRiskStore(), new FakeMembers()).Handle(new GetEngagementRisksQuery(TestData.Tenant, page, 20), default);

    [Fact]
    public Task UnknownSortIsRejected() =>
        Expect.Failure(() => new GetEngagementRisksQueryHandler(new TestActor(), new FakeRiskStore(), new FakeMembers())
            .Handle(new(TestData.Tenant, 1, 20, new(null, "score")), default), 400, "INVALID_FILTER");

    [Fact]
    public Task OtherAssociationIsRefused() => Expect.Failure(() => Get(new TestActor { TenantId = Guid.NewGuid() }), 403, "FORBIDDEN");

    [Theory]
    [InlineData(EngagementSort.Name)]
    [InlineData(EngagementSort.Attention)]
    [InlineData(EngagementSort.TermEnd)]
    public void AnalysisKeepsMemberOnTheSamePageEvenWhenItsSnapshotHasAnOlderName(string sort)
    {
        var roster = Enumerable.Range(1, 21)
            .Select(i => new EngagementMember(TestData.Tenant, Guid.NewGuid(), Guid.NewGuid(), $"Doanh nghiệp {i:D2}"))
            .ToArray();
        var member = roster[19];
        var rows = roster.Select(m => EngagementDashboard.Row(m)).ToArray();
        var query = new EngagementQuery(null, sort);
        var firstPage = EngagementDashboard.Apply(rows, query).Take(20).Select(row => row.CompanyId).ToArray();
        Assert.Equal(member.CompanyId, firstPage[^1]);

        var facts = new MemberAssessmentFacts(member.TenantId, member.CompanyId, member.MembershipId,
            "Tên cũ", [], TestData.T0.AddDays(-30), TestData.T0, null, false, null, false, null, null, []);
        var result = new StoredMemberAssessment(MemberAssessmentContract.Version, facts, new MemberAssessment(["Hoạt động gần đây"], []));
        var job = new BizConnect.InsightsAudit.Domain.Entities.EngagementNarrativeJob { AnalysisId = Guid.NewGuid(), CompletedAt = TestData.T0 };
        rows[19] = EngagementDashboard.Row(member, result: result, job: job);

        Assert.Equal(member.CompanyName, rows[19].CompanyName);
        Assert.Equal(job.AnalysisId, rows[19].Recommendation?.AnalysisId);
        Assert.Equal(firstPage, EngagementDashboard.Apply(rows, query).Take(20).Select(row => row.CompanyId).ToArray());
    }
}
