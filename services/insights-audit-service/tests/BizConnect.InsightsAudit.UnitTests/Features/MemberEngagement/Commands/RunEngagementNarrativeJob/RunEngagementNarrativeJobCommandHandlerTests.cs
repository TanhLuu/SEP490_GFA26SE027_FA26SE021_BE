using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RunEngagementNarrativeJob;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.RunEngagementNarrativeJob;

public sealed class RunEngagementNarrativeJobCommandHandlerTests
{
    private readonly FakeNarrativeJobs _jobs = new();
    private readonly FakeNarrative _ai = new();
    private readonly FakePackagePolicy _policy = new();

    private Task Run(int attempts = 1) => new RunEngagementNarrativeJobCommandHandler(_jobs, _policy, _ai).Handle(
        new RunEngagementNarrativeJobCommand(new EngagementNarrativeJob { JobId = Guid.NewGuid(), TenantId = TestData.Tenant, CompanyId = Guid.NewGuid(), Attempts = attempts }, Guid.NewGuid()), default);

    [Fact]
    public async Task CompletedAnalysisIsStored()
    {
        await Run();

        Assert.NotNull(_jobs.Completed!.Value.Result);
        Assert.Null(_jobs.Completed.Value.Error);
    }

    [Fact]
    public async Task UnexpectedErrorFailsWithPublicCode()
    {
        _ai.Failure = new InvalidOperationException("provider said: secret");

        await Run();

        Assert.Equal("AI_DEPENDENCY_UNAVAILABLE", _jobs.Completed!.Value.Error);
    }

    [Fact]
    public async Task BusyProviderWaitsForItsTurn()
    {
        _ai.Failure = new InsightsFailure(InsightsFailureKind.Unavailable, "AI_BUSY");

        await Run();

        Assert.True(_jobs.Deferred);
        Assert.Null(_jobs.Completed);
    }

    [Fact]
    public async Task PackageWithoutAnalyticsFailsTheJob()
    {
        _policy.Disabled = "ADVANCED_ANALYTICS";

        await Run();

        Assert.Equal("PACKAGE_CAPABILITY_DISABLED", _jobs.Completed!.Value.Error);
    }

    [Theory]
    [InlineData(5, null)]
    [InlineData(6, "AI_ANALYSIS_RECOVERY_EXHAUSTED")]
    public async Task JobGivesUpAfterFiveAttempts(int attempts, string? error)
    {
        await Run(attempts);

        Assert.Equal(error, _jobs.Completed!.Value.Error);
    }
}
