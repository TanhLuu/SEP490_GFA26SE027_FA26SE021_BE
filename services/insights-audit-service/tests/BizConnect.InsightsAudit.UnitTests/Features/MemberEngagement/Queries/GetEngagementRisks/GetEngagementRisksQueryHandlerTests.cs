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
}
