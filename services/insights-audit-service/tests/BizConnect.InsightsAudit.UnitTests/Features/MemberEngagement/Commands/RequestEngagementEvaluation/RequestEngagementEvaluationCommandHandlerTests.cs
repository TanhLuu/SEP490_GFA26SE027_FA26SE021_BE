using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.RequestEngagementEvaluation;

/// <summary>
/// An administrator's "evaluate again" runs the association evaluation at most every ten minutes, because each run reads
/// every member's sources, unless the association changed its classification settings since the last run.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RequestEngagementEvaluationCommandHandlerTests
{
    private readonly FakeFlagStore _flags = new();
    private readonly FakeSettingsStore _settings = new();
    private readonly FakeSender _sender = new();

    private void EvaluatedAgo(TimeSpan ago) =>
        _flags.Evaluations.Add(new EngagementEvaluation { EvaluationId = Guid.NewGuid(), TenantId = TestData.Tenant, EvaluatedAt = TestData.T0 - ago });

    private void SettingsChangedAgo(TimeSpan ago) =>
        _settings.Rows[TestData.Tenant] = new EngagementTenantSettings { TenantId = TestData.Tenant, UpdatedAt = TestData.T0 - ago, Version = 1 };

    private Task<Application.Features.MemberEngagement.EngagementEvaluationResult> Request(TestActor? actor = null) =>
        new RequestEngagementEvaluationCommandHandler(actor ?? new TestActor(), _flags, _sender, new FixedClock(TestData.T0), _settings)
            .Handle(new(TestData.Tenant), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task FirstRequestRunsTheEvaluationOfTheAssociation()
    {
        var result = await Request();

        Assert.Same(FakeSender.Result, result);
        Assert.Equal(TestData.Tenant, Assert.IsType<EvaluateEngagementFlagsCommand>(Assert.Single(_sender.Sent)).TenantId);
    }

    [Trait("Type", "B")]
    [Theory]
    [InlineData(599, false)]
    [InlineData(600, true)]
    public async Task ARerunWaitsTenMinutes(int secondsAgo, bool runs)
    {
        EvaluatedAgo(TimeSpan.FromSeconds(secondsAgo));

        if (runs) await Request();
        else await Expect.Failure(() => Request(), 429, "ENGAGEMENT_EVALUATION_TOO_SOON");

        Assert.Equal(runs ? 1 : 0, _sender.Sent.Count);
    }

    [Trait("Type", "N")]
    [Fact]
    public Task SettingsChangedAfterEvaluationAllowImmediateRerun() => ChangedSettingsAllowAnImmediateRerun(30, true);

    [Trait("Type", "A")]
    [Fact]
    public Task OlderSettingsCannotBypassEvaluationCooldown() => ChangedSettingsAllowAnImmediateRerun(90, false);

    private async Task ChangedSettingsAllowAnImmediateRerun(int settingsChangedSecondsAgo, bool runs)
    {
        EvaluatedAgo(TimeSpan.FromSeconds(60));
        SettingsChangedAgo(TimeSpan.FromSeconds(settingsChangedSecondsAgo));

        if (runs) await Request();
        else await Expect.Failure(() => Request(), 429, "ENGAGEMENT_EVALUATION_TOO_SOON");

        Assert.Equal(runs ? 1 : 0, _sender.Sent.Count);
    }
}
