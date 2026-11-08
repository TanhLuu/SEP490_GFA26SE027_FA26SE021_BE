using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration;

// FN-058-05 Manage member classifiers (Super Admin)
public sealed class EngagementModelAdministrationTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();
    private AiAdministrationActions Actions() => new(_actor, _tenants, _ai, _ai, _ai);

    [Fact, UnitCase("FN-058-05", "UTCID07", "N", Pre = "Super Admin signed in", Input = "train SYNTHETIC without parameters, activate",
        Return = "Forwarded with the administrator as author and default parameters")]
    public async Task FN058_05_UTCID07_TrainingCarriesTheAuthor()
    {
        await Actions().ExecuteAsync(AiAdminOperation.TrainEngagementModel, null, null, new AiEngagementTrainRequest("SYNTHETIC", true), "corr", default);

        var sent = Assert.IsType<AiEngagementTrainCommand>(Assert.Single(_ai.Calls).Body);
        Assert.Equal((_actor.AccountId!.Value, true, 400, 150, (string?)null), (sent.ActorAccountId, sent.Activate, sent.Parameters.Companies, sent.Parameters.RfTrees, sent.Csv));
    }

    [Fact, UnitCase("FN-058-05", "UTCID08", "A", Pre = "Super Admin signed in", Input = "train from CSV without data / SYNTHETIC with data",
        Return = "No outbound call", Exception = "ApplicationValidationException")]
    public async Task FN058_05_UTCID08_SourceAndDataMustMatch()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Actions().ExecuteAsync(AiAdminOperation.TrainEngagementModel, null, null, new AiEngagementTrainRequest("CSV", false), "corr", default));
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Actions().ExecuteAsync(AiAdminOperation.TrainEngagementModel, null, null, new AiEngagementTrainRequest("SYNTHETIC", false, Csv: "a,b"), "corr", default));
        Assert.Empty(_ai.Calls);
    }

    [Fact, UnitCase("FN-058-05", "UTCID09", "B", Pre = "Super Admin signed in", Input = "activate / set threshold with a model id that is not a GUID",
        Return = "No outbound call", Exception = "ApplicationValidationException")]
    public async Task FN058_05_UTCID09_ModelIdMustBeAGuid()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Actions().ExecuteAsync(AiAdminOperation.ActivateEngagementModel, "model-1", null, null, "corr", default));
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Actions().ExecuteAsync(AiAdminOperation.SetEngagementModelThreshold, "model-1", null, new AiEngagementThresholdRequest(0.4), "corr", default));
        Assert.Empty(_ai.Calls);
    }

    [Fact, UnitCase("FN-058-05", "UTCID10", "A", Pre = "Signed-in account is not Super Admin", Input = "list classifiers",
        Return = "No outbound call", Exception = "ForbiddenException")]
    public async Task FN058_05_UTCID10_OnlySuperAdmin()
    {
        _actor.IsSuperAdmin = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => Actions().ExecuteAsync(AiAdminOperation.EngagementModels, null, null, null, "corr", default));
        Assert.Empty(_ai.Calls);
    }

    [Fact, UnitCase("FN-058-05", "UTCID13", "N", Pre = "Super Admin signed in; pooled outcomes from Insights", Input = "train OBSERVED with the pooled CSV",
        Return = "Forwarded with source OBSERVED and the data")]
    public async Task FN058_05_UTCID13_ObservedOutcomesAreForwarded()
    {
        await Actions().ExecuteAsync(AiAdminOperation.TrainEngagementModel, null, null, new AiEngagementTrainRequest("OBSERVED", true, Csv: "company_key,non_renewal"), "corr", default);

        var sent = Assert.IsType<AiEngagementTrainCommand>(Assert.Single(_ai.Calls).Body);
        Assert.Equal(("OBSERVED", "company_key,non_renewal"), (sent.Source, sent.Csv));
    }

    // Body produced by ai-service EngagementModelAdministration.view for a real training run (08/11/2026).
    private const string AiModelJson = """
{"id": "5d7ec1b0-92f8-4650-a37e-922d5c4073ac", "model_version": "renewal-20261108T040733Z-0b2fea", "source": "SYNTHETIC", "synthetic": true, "is_active": true, "selected_algorithm": "random_forest", "threshold": 0.46, "trained_threshold": 0.46, "threshold_source": "TRAINED", "threshold_curve": [{"threshold": 0.2, "precision": 0.3088, "recall": 0.9545, "f1": 0.4667, "flagged_share": 0.9067}, {"threshold": 0.22, "precision": 0.3088, "recall": 0.9545, "f1": 0.4667, "flagged_share": 0.9067}, {"threshold": 0.24, "precision": 0.3231, "recall": 0.9545, "f1": 0.4828, "flagged_share": 0.8667}, {"threshold": 0.26, "precision": 0.35, "recall": 0.9545, "f1": 0.5122, "flagged_share": 0.8}, {"threshold": 0.28, "precision": 0.3559, "recall": 0.9545, "f1": 0.5185, "flagged_share": 0.7867}, {"threshold": 0.3, "precision": 0.3684, "recall": 0.9545, "f1": 0.5316, "flagged_share": 0.76}, {"threshold": 0.32, "precision": 0.3704, "recall": 0.9091, "f1": 0.5263, "flagged_share": 0.72}, {"threshold": 0.34, "precision": 0.3725, "recall": 0.8636, "f1": 0.5205, "flagged_share": 0.68}, {"threshold": 0.36, "precision": 0.375, "recall": 0.8182, "f1": 0.5143, "flagged_share": 0.64}, {"threshold": 0.38, "precision": 0.3864, "recall": 0.7727, "f1": 0.5152, "flagged_share": 0.5867}, {"threshold": 0.4, "precision": 0.4048, "recall": 0.7727, "f1": 0.5312, "flagged_share": 0.56}, {"threshold": 0.42, "precision": 0.425, "recall": 0.7727, "f1": 0.5484, "flagged_share": 0.5333}, {"threshold": 0.44, "precision": 0.4359, "recall": 0.7727, "f1": 0.5574, "flagged_share": 0.52}, {"threshold": 0.46, "precision": 0.4474, "recall": 0.7727, "f1": 0.5667, "flagged_share": 0.5067}, {"threshold": 0.48, "precision": 0.4444, "recall": 0.7273, "f1": 0.5517, "flagged_share": 0.48}, {"threshold": 0.5, "precision": 0.4286, "recall": 0.6818, "f1": 0.5263, "flagged_share": 0.4667}, {"threshold": 0.52, "precision": 0.4688, "recall": 0.6818, "f1": 0.5556, "flagged_share": 0.4267}, {"threshold": 0.54, "precision": 0.4516, "recall": 0.6364, "f1": 0.5283, "flagged_share": 0.4133}, {"threshold": 0.56, "precision": 0.4643, "recall": 0.5909, "f1": 0.52, "flagged_share": 0.3733}, {"threshold": 0.58, "precision": 0.4815, "recall": 0.5909, "f1": 0.5306, "flagged_share": 0.36}, {"threshold": 0.6, "precision": 0.5, "recall": 0.5455, "f1": 0.5217, "flagged_share": 0.32}, {"threshold": 0.62, "precision": 0.5, "recall": 0.5, "f1": 0.5, "flagged_share": 0.2933}, {"threshold": 0.64, "precision": 0.5, "recall": 0.5, "f1": 0.5, "flagged_share": 0.2933}, {"threshold": 0.66, "precision": 0.5, "recall": 0.5, "f1": 0.5, "flagged_share": 0.2933}, {"threshold": 0.68, "precision": 0.5, "recall": 0.5, "f1": 0.5, "flagged_share": 0.2933}, {"threshold": 0.7, "precision": 0.5556, "recall": 0.4545, "f1": 0.5, "flagged_share": 0.24}, {"threshold": 0.72, "precision": 0.5714, "recall": 0.3636, "f1": 0.4444, "flagged_share": 0.1867}, {"threshold": 0.74, "precision": 0.5714, "recall": 0.3636, "f1": 0.4444, "flagged_share": 0.1867}, {"threshold": 0.76, "precision": 0.6154, "recall": 0.3636, "f1": 0.4571, "flagged_share": 0.1733}, {"threshold": 0.78, "precision": 0.5455, "recall": 0.2727, "f1": 0.3636, "flagged_share": 0.1467}, {"threshold": 0.8, "precision": 0.5714, "recall": 0.1818, "f1": 0.2759, "flagged_share": 0.0933}], "metrics": {"logistic_regression": {"validation": {"auc": 0.6835, "f1": 0.5625, "precision": 0.4286, "recall": 0.8182, "brier": 0.2389}, "test": {"auc": 0.7769, "f1": 0.5806, "precision": 0.439, "recall": 0.8571, "brier": 0.2067}}, "random_forest": {"validation": {"auc": 0.7303, "f1": 0.5667, "precision": 0.4474, "recall": 0.7727, "brier": 0.2213}, "test": {"auc": 0.7518, "f1": 0.5714, "precision": 0.4571, "recall": 0.7619, "brier": 0.2043}}}, "parameters": {"seed": 20261108, "lr_c": 1.0, "rf_trees": 150, "rf_max_depth": 6, "rf_min_samples_leaf": 5, "companies": 100, "observations_per_company": 5}, "training_rows": 499, "positive_rows": 125, "created_by_account_id": "4afdb76f-1661-4b41-a41e-167f936d3ba5", "trained_at": "2026-11-08T04:07:33.928336Z"}
""";

    [Fact, UnitCase("FN-058-05", "UTCID11", "N", Pre = "Response body of ai-service for a trained classifier", Input = "deserialize with the client's snake-case options",
        Return = "Every field of the allowlisted response is read: curve of 31 points, test metrics, parameters")]
    public void FN058_05_UTCID11_AiResponseMatchesTheContract()
    {
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower };
        var model = System.Text.Json.JsonSerializer.Deserialize<AiEngagementModelResponse>(AiModelJson, options)!;
        Assert.Equal(31, model.ThresholdCurve.Count);
        Assert.True(model.Metrics[model.SelectedAlgorithm]["test"]["auc"] > 0);
        Assert.Equal(100, model.Parameters["companies"]);
        Assert.Equal(("SYNTHETIC", "TRAINED", true), (model.Source, model.ThresholdSource, model.IsActive));
        Assert.InRange(model.ThresholdCurve[0].FlaggedShare, 0, 1);
    }
}
