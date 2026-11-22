using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class RecommendationSetStateRules
{
    internal static void Start(this RecommendationSetState recommendationSetState, DateTimeOffset now) => recommendationSetState.DirtySince = now.ToUniversalTime();
    public static bool IsDue(this RecommendationSetState recommendationSetState, DateTimeOffset now) => recommendationSetState.DirtySince is not null &&
        (recommendationSetState.NextAttemptAt is null || recommendationSetState.NextAttemptAt <= now) && (recommendationSetState.LockedUntil is null || recommendationSetState.LockedUntil <= now);
    /// <summary>Requests a refresh. An already pending refresh keeps its retry schedule.</summary>
    public static void MarkDirty(this RecommendationSetState recommendationSetState, DateTimeOffset now)
    {
        if (recommendationSetState.DirtySince is not null) return;
        recommendationSetState.DirtySince = now.ToUniversalTime(); recommendationSetState.NextAttemptAt = null; recommendationSetState.Version++;
    }
    public static void Claim(this RecommendationSetState recommendationSetState, DateTimeOffset now, TimeSpan lease)
    {
        if (!recommendationSetState.IsDue(now)) throw new InvalidOperationException("Recommendation set is not due.");
        recommendationSetState.LockedUntil = (now + lease).ToUniversalTime(); recommendationSetState.Version++;
    }
    /// <summary>Keeps the previous results and schedules a retry; the list stays pending.</summary>
    public static void Fail(this RecommendationSetState recommendationSetState, string code, DateTimeOffset now, TimeSpan delay)
    {
        recommendationSetState.Attempts = Math.Min(recommendationSetState.Attempts + 1, 1000); recommendationSetState.NextAttemptAt = (now + delay).ToUniversalTime();
        recommendationSetState.LockedUntil = null; recommendationSetState.LastErrorCode = code.Length <= 80 ? code : code[..80]; recommendationSetState.Version++;
    }
    internal static void Succeed(this RecommendationSetState recommendationSetState, long subjectVersion, string candidateSetVersion, Guid? runId, DateTimeOffset now)
    {
        recommendationSetState.DirtySince = null; recommendationSetState.Attempts = 0; recommendationSetState.NextAttemptAt = null; recommendationSetState.LockedUntil = null; recommendationSetState.LastErrorCode = null;
        recommendationSetState.SubjectVersion = subjectVersion; recommendationSetState.CandidateSetVersion = candidateSetVersion; recommendationSetState.AiRecommendationRunId = runId;
        recommendationSetState.GeneratedAt = now.ToUniversalTime(); recommendationSetState.Version++;
    }
    /// <summary>Exponential retry delay: 2, 4, 8 … minutes, capped at one hour.</summary>
    public static TimeSpan Backoff(int attempts) => TimeSpan.FromMinutes(Math.Min(60, 1 << Math.Clamp(attempts + 1, 1, 6)));
}
