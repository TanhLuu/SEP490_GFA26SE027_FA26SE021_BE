using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSettings;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.UpdateEngagementSettings;

/// <summary>
/// Sharing data for training and the alert threshold are the association administrator's decision, made on the version
/// read. An association that never chose starts from sharing nothing; the threshold stays within 5–95% and is rounded.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateEngagementSettingsCommandHandlerTests
{
    private readonly FakeSettingsStore _store = new();
    private readonly TestActor _admin = new();

    private Task<EngagementTenantSettingsView> Update(bool share, double? threshold, int version, TestActor? actor = null) =>
        new UpdateEngagementSettingsCommandHandler(actor ?? _admin, _store, new FixedClock(TestData.T0))
            .Handle(new(TestData.Tenant, new(share, threshold, version)), default);

    private EngagementTenantSettings Stored(int version) =>
        _store.Rows[TestData.Tenant] = new EngagementTenantSettings { TenantId = TestData.Tenant, ShareForTraining = false, Threshold = 0.5m, Version = version };

    [Trait("Type", "N")]
    [Fact]
    public async Task FirstChoiceStartsFromTheDefaultThatSharesNothing()
    {
        var view = await Update(false, 0.3, 0);

        Assert.Equal((false, (double?)0.3, (DateTimeOffset?)TestData.T0, 1), (view.ShareForTraining, view.Threshold, view.UpdatedAt, view.Version));
        Assert.Equal((TestData.Tenant, true), Assert.Single(_store.Saves));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AdministratorTurnsOnSharingAndTheThresholdIsRounded()
    {
        Stored(2);

        var view = await Update(true, 0.336, 2);

        Assert.Equal((true, (double?)0.34, 3), (view.ShareForTraining, view.Threshold, view.Version));
        Assert.Equal((TestData.Tenant, false), Assert.Single(_store.Saves));
        Assert.Equal(_admin.AccountId, _store.Rows[TestData.Tenant].UpdatedByAccountId);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task ThresholdBelowMinimumIsRejected() => ThresholdStaysBetweenFiveAndNinetyFivePercent(0.04, false);

    [Trait("Type", "B")]
    [Fact]
    public Task MinimumThresholdIsAccepted() => ThresholdStaysBetweenFiveAndNinetyFivePercent(0.05, true);

    [Trait("Type", "B")]
    [Fact]
    public Task MaximumThresholdIsAccepted() => ThresholdStaysBetweenFiveAndNinetyFivePercent(0.95, true);

    [Trait("Type", "A")]
    [Fact]
    public Task ThresholdAboveMaximumIsRejected() => ThresholdStaysBetweenFiveAndNinetyFivePercent(0.96, false);

    private async Task ThresholdStaysBetweenFiveAndNinetyFivePercent(double threshold, bool accepted)
    {
        if (accepted) Assert.Equal(threshold, (await Update(false, threshold, 0)).Threshold);
        else await Expect.Failure(() => Update(false, threshold, 0), 400, "INVALID_ENGAGEMENT_THRESHOLD");

        Assert.Equal(accepted ? 1 : 0, _store.Saves.Count);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ChangeBasedOnAnOldVersionIsRejected()
    {
        var stored = Stored(2);

        await Expect.Failure(() => Update(true, 0.3, 1), 409, "ENGAGEMENT_SETTINGS_CONFLICT");

        Assert.Equal((false, 0.5m, 2), (stored.ShareForTraining, stored.Threshold, stored.Version));
        Assert.Empty(_store.Saves);
    }
}
