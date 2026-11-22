namespace BizConnect.InsightsAudit.Domain.Entities;

/// <summary>One classification run of an association's members: the model used and the resulting counts.</summary>
public sealed class EngagementEvaluation
{
    public Guid EvaluationId { get; set; }
    public Guid TenantId { get; set; }
    /// <summary>Vietnam calendar day of the run; one evaluation per association and day (a rerun replaces it).</summary>
    public DateOnly PeriodDate { get; set; }
    public DateTimeOffset WindowStart { get; set; }
    public DateTimeOffset WindowEnd { get; set; }
    public DateTimeOffset EvaluatedAt { get; set; }
    public string? ModelVersion { get; set; }
    public string? Algorithm { get; set; }
    /// <summary>Model metadata returned by the AI service (threshold, synthetic flag, test metrics).</summary>
    public string? ModelJson { get; set; }
    public int Members { get; set; }
    public int NeedsAttention { get; set; }
    public int InsufficientData { get; set; }
    public int Skipped { get; set; }
}
