
namespace BizConnect.B2BNetworking.Domain.Entities;

/// <summary>
/// Refresh state and last successful run of one persisted partner-recommendation list.
/// The list needs a refresh while <see cref="DirtySince"/> is set; a successful run stores the subject
/// and candidate-set versions it was computed from, so later changes are detected by comparison.
/// </summary>
/// <summary>
/// Refresh state and last successful run of one persisted partner-recommendation list.
/// The list needs a refresh while <see cref="DirtySince"/> is set; a successful run stores the subject
/// and candidate-set versions it was computed from, so later changes are detected by comparison.
/// </summary>
public abstract class RecommendationSetState
{
    public DateTimeOffset? DirtySince { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public string? LastErrorCode { get; set; }
    public long? SubjectVersion { get; set; }
    public string? CandidateSetVersion { get; set; }
    public Guid? AiRecommendationRunId { get; set; }
    public DateTimeOffset? GeneratedAt { get; set; }
    public long Version { get; set; }
}
