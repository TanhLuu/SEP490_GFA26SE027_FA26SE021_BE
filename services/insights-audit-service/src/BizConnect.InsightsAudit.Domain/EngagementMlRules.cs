namespace BizConnect.InsightsAudit.Domain;

public static class EngagementMlRules
{
    public const string CheckSql = "(risk_probability IS NULL AND ml_model_version IS NULL AND (ml_status IS NULL OR ml_status IN ('RULES_ONLY','MODEL_UNAVAILABLE','INSUFFICIENT_DATA'))) OR (risk_probability IS NOT NULL AND risk_probability BETWEEN 0 AND 1 AND ml_model_version IS NOT NULL AND btrim(ml_model_version) <> '' AND ml_status IS NOT NULL AND ml_status IN ('PREDICTED','DEMO_PREDICTED'))";

    public static bool Valid(decimal? probability, string? version, string? status) =>
        probability is null
            ? version is null && status is null or "RULES_ONLY" or "MODEL_UNAVAILABLE" or "INSUFFICIENT_DATA"
            : probability is >= 0 and <= 1 && decimal.Round(probability.Value, 8) == probability &&
              !string.IsNullOrWhiteSpace(version) && version.Length <= 128 && status is "PREDICTED" or "DEMO_PREDICTED";
}
