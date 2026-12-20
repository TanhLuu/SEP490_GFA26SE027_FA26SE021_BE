using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementNarrativeJob;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries.GetEngagementNarrativeJob;

/// <summary>
/// An AI analysis job is visible only to the account that requested it. A result built from payment facts needs the
/// financial permission, and a finished result needs the current package; a queued status is answered locally.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetEngagementNarrativeJobQueryHandlerTests
{
    private readonly FakeNarrativeJobs _jobs = new();
    private readonly FakePackagePolicy _policy = new();
    private readonly TestActor _requester = new();

    private Task<EngagementNarrativeJobView> Get(Guid id, TestActor? actor = null) =>
        new GetEngagementNarrativeJobQueryHandler(actor ?? _requester, _jobs, _policy).Handle(new GetEngagementNarrativeJobQuery(TestData.Tenant, id), default);

    [Trait("Type", "N")]
    [Fact]
    public Task QueuedJobRemainsVisibleWhenPackageChanges() => FinishedResultNeedsTheCurrentPackage(EngagementJobStatus.QUEUED, true);

    [Trait("Type", "A")]
    [Fact]
    public Task CompletedResultRequiresCurrentPackage() => FinishedResultNeedsTheCurrentPackage(EngagementJobStatus.SUCCEEDED, false);

    private async Task FinishedResultNeedsTheCurrentPackage(EngagementJobStatus status, bool visible)
    {
        _policy.Disabled = "ADVANCED_ANALYTICS";
        var job = _jobs.Add(_requester.AccountId!.Value, status);

        if (visible) Assert.Equal(job, await Get(job.JobId));
        else await Expect.Failure(() => Get(job.JobId), 403, "PACKAGE_CAPABILITY_DISABLED");
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AnotherAccountsJobIsNotFound()
    {
        var job = _jobs.Add(Guid.NewGuid(), EngagementJobStatus.SUCCEEDED);

        await Expect.Failure(() => Get(job.JobId), 404, "AI_ANALYSIS_JOB_NOT_FOUND");
    }
}
