using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RunEngagementNarrativeJob;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.RunEngagementNarrativeJob;

/// <summary>
/// The worker settles every leased job: a stored AI result, a later turn while the provider is busy, or a public error
/// code. It stops when the lease is lost, rechecks the package and gives up after five recovery attempts. Provider
/// details never reach the job status.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RunEngagementNarrativeJobCommandHandlerTests
{
    private readonly FakeNarrativeJobs _jobs = new();
    private readonly FakeNarrative _ai = new();
    private readonly FakePackagePolicy _policy = new();

    private Task Run(int attempts = 1, bool prepared = false) => new RunEngagementNarrativeJobCommandHandler(_jobs, _policy, _ai).Handle(
        new RunEngagementNarrativeJobCommand(new EngagementNarrativeJob
        {
            JobId = Guid.NewGuid(), TenantId = TestData.Tenant, CompanyId = Guid.NewGuid(), Attempts = attempts,
            PreparedSummaryJson = prepared ? "{}" : null, SubjectVersion = prepared ? "v1" : null, ExpectedLevel = prepared ? "LOW" : null
        }, Guid.NewGuid()), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task PreparesTheFactsOnceAndStoresTheAnalysis()
    {
        await Run();

        Assert.Equal((1, 1, 1), (_ai.PrepareCalls, _jobs.PrepareCalls, _ai.AnalyzeCalls));
        Assert.NotNull(_jobs.Completed!.Value.Result);
        Assert.Null(_jobs.Completed.Value.Error);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task LostLeaseStopsBeforeTheAiIsCalled()
    {
        _jobs.PrepareAccepted = false;

        await Run();

        // Another worker owns the job now; this one writes nothing.
        Assert.Equal(0, _ai.AnalyzeCalls);
        Assert.Null(_jobs.Completed);
    }

    [Trait("Type", "B")]
    [Fact]
    public Task FifthRecoveryAttemptCanCallAi() => RecoveryIsLimitedToFiveAttempts(5, null);

    [Trait("Type", "A")]
    [Fact]
    public Task SixthRecoveryAttemptIsRejected() => RecoveryIsLimitedToFiveAttempts(6, "AI_ANALYSIS_RECOVERY_EXHAUSTED");

    private async Task RecoveryIsLimitedToFiveAttempts(int attempts, string? error)
    {
        await Run(attempts);

        Assert.Equal(error, _jobs.Completed!.Value.Error);
        Assert.Equal(error is null ? 1 : 0, _ai.AnalyzeCalls);
    }

    [Trait("Type", "A")]
    [Theory]
    [InlineData("exception", "AI_DEPENDENCY_UNAVAILABLE")]
    [InlineData("INTERNAL_CONNECTION_FAILED", "AI_DEPENDENCY_UNAVAILABLE")]
    [InlineData("AI_PROVIDER_TIMEOUT", "AI_PROVIDER_TIMEOUT")]
    public async Task OnlyPublicErrorCodesReachTheStatus(string failure, string error)
    {
        _ai.Failure = failure == "exception"
            ? new InvalidOperationException("provider said: secret")
            : new InsightsFailure(InsightsFailureKind.Unavailable, failure);

        await Run();

        Assert.Null(_jobs.Completed!.Value.Result);
        Assert.Equal(error, _jobs.Completed.Value.Error);
    }
}
