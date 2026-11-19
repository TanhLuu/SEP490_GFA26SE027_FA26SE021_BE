using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>
/// Shared matching steps: ranks eligible association members for a business post through the AI Service, revalidates the result
/// against fresh B2B state and stores it as the subject's current recommendation list. An owner request
/// returns the requested top K; the stored list keeps up to <see cref="MatchingLimits.MaxTopK"/>.
/// While the AI Service is unreachable, too slow or invalid, <see cref="BasicMatching"/> ranks instead, unless the
/// subject still has a current AI-verified list: that one is kept and the refresh is retried. AI switched off on purpose
/// (<see cref="MatchingAvailabilityCodes"/>) always uses the basic ranking.
/// </summary>
public sealed class MatchingActions(MatchingContextBuilder builder, IB2BMatchingAiClient ai, MatchingLimits limits,
    IRecommendationStore store, IClock clock, ILogger<MatchingActions> logger, IRecommendationNotifier? notifier = null,
    IMatchingAvailability? availability = null)
{
    /// <summary>Background refresh of a stored list; eligibility failures surface as 4xx <see cref="RequestFailure"/>.</summary>
    public async Task SystemNeedAsync(Guid need, Guid tenant, CancellationToken ct)
    {
        var context = await builder.SystemNeedAsync(need, tenant, null, ct);
        await RunAsync(context, ids => builder.SystemNeedAsync(need, tenant, ids, ct), interactive: false, ct);
    }
    public async Task<RecommendationsView> RunAsync(MatchingContext context, Func<IReadOnlyCollection<Guid>, Task<MatchingContext>> fresh,
        bool interactive, CancellationToken ct)
    {
        // A current AI-verified list is better than a basic one: keep it and let the failure retry the refresh.
        var stored = await store.NeedSetAsync(context.Subject.SubjectId, context.TenantId, ct);
        var allowBasic = stored is null || !MatchingText.IsVerified(stored.CandidateSetVersion) ||
            stored.SubjectVersion != context.Subject.SubjectVersion;
        var (result, basic) = await RankAsync(context, interactive, allowBasic, ct);
        var current = await fresh(context.Candidates.Select(x => x.CompanyId).ToArray());
        RecommendationsView view;
        try { view = MatchingResponseValidation.Validate(context, current, result, limits.SupplyPlanCandidates, basic); }
        catch (RequestFailure e) when (!basic && allowBasic && e.Code == "AI_MATCHING_INVALID_RESPONSE")
        {
            logger.LogWarning("AI matching answer for {SubjectType} {SubjectId} was invalid; using the basic ranking",
                context.Subject.SubjectType, context.Subject.SubjectId);
            (result, basic) = (BasicMatching.Rank(context), true);
            view = MatchingResponseValidation.Validate(context, current, result, limits.SupplyPlanCandidates, basic);
        }
        try { await PersistAsync(context, result.RecommendationRunId, view, basic, notify: !interactive, ct); }
        catch (Exception error) when (interactive && error is not OperationCanceledException)
        {
            // The caller still gets its fresh ranking; the background refresh will store the list later.
            logger.LogWarning("Recommendation list for {SubjectType} {SubjectId} was not stored ({Error})",
                context.Subject.SubjectType, context.Subject.SubjectId, error.GetType().Name);
        }
        return view;
    }

    /// <summary>The AI ranking, or the basic one when the AI Service cannot answer and a basic list is acceptable.</summary>
    private async Task<(AiMatchingResult Result, bool Basic)> RankAsync(MatchingContext context, bool interactive, bool allowBasic,
        CancellationToken ct)
    {
        // A post without content of its own is not ranked; its list is stored empty so the owner is asked to describe it.
        if (!MatchingText.Meaningful(context.Subject))
            return (new AiMatchingResult(context.TenantId, context.Subject.SubjectType, context.Subject.SubjectId, []), false);
        // AI switched off on purpose replaces even a current AI-verified list. Background runs do not ask it again
        // until the state expires; an owner's refresh still asks, so switching AI back on shows at once.
        var off = availability is not null && await availability.OffAsync(context.TenantId, clock.UtcNow, ct);
        if (off && !interactive) return (BasicMatching.Rank(context), true);
        if (allowBasic && !off && availability is not null && await availability.PausedAsync(clock.UtcNow, ct))
            return (BasicMatching.Rank(context), true);
        try
        {
            var result = await CallAsync(token => ai.RecommendCompaniesForNeedAsync(context, token),
                interactive ? limits.InteractiveTimeoutSeconds : limits.TimeoutSeconds, ct);
            if (availability is not null) await availability.RecoveredAsync(context.TenantId, ct);
            // A successful AI answer stands even when it has no partners: the basic ranking never fills it in.
            return (result, false);
        }
        catch (RequestFailure e) when (e.Status is 502 or 503 or 504 && (allowBasic || off || MatchingAvailabilityCodes.Off(e.Code)))
        {
            if (availability is not null)
            {
                if (MatchingAvailabilityCodes.Off(e.Code))
                    await availability.TurnedOffAsync(MatchingAvailabilityCodes.TenantOnly(e.Code) ? context.TenantId : null, clock.UtcNow,
                        TimeSpan.FromSeconds(limits.AiOffRecheckSeconds), ct);
                // A slow answer to an owner waiting on the page is not an outage; real failures pause AI for everyone.
                else if (!(interactive && e.Code == "AI_MATCHING_TIMEOUT"))
                    await availability.FailedAsync(clock.UtcNow, TimeSpan.FromSeconds(limits.AiRetryAfterSeconds), ct);
            }
            logger.LogWarning("AI matching for {SubjectType} {SubjectId} unavailable ({Code}); using the basic ranking",
                context.Subject.SubjectType, context.Subject.SubjectId, e.Code);
            return (BasicMatching.Rank(context), true);
        }
    }

    private async Task PersistAsync(MatchingContext context, Guid? runId, RecommendationsView view, bool basic, bool notify, CancellationToken ct)
    {
        var key = new RecommendationKey(context.Subject.SubjectType, context.Subject.SubjectId, context.TenantId);
        var versions = context.Candidates.ToDictionary(x => x.CompanyId, x => x.SourceVersion);
        var items = view.Items.Select(x => new RecommendedCompany(x.CompanyId, x.LexicalScore, versions[x.CompanyId], x.ScoreKind, x.RelatedPost?.BusinessNeedId,
            context.Candidates.First(c => c.CompanyId == x.CompanyId).Posts?.FirstOrDefault(p => p.BusinessNeedId == x.RelatedPost?.BusinessNeedId)?.SourceVersion)).ToArray();
        var now = clock.UtcNow;
        var fresh = await store.RecordRecommendedAsync(key.SubjectId, items.Select(x => x.CompanyId).ToArray(), now, ct);
        // A basic list keeps the candidate-set hash under its own prefix: the sweep retries AI later without losing change detection.
        var version = basic ? MatchingText.BasicVersion(context.CandidateSetVersion) : context.CandidateSetVersion;
        if (!await store.SaveAsync(key, context.Subject.SubjectVersion, version!, runId, items, now, ct))
        {
            logger.LogInformation("Recommendation list for {SubjectType} {SubjectId} changed concurrently; kept the newer state",
                key.SubjectType, key.SubjectId);
            return;
        }
        // A partner is announced once per need (first recommendation); an owner who asked interactively is already looking.
        if (notify && fresh > 0 && notifier is not null && context.OwnerCompanyId is { } owner)
        {
            try { await notifier.NewRecommendationsAsync(owner, key.SubjectId, key.TenantId, fresh, ct); }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogWarning("Recommendation notification for need {NeedId} failed ({Error})", key.SubjectId, error.GetType().Name);
            }
        }
    }

    private static async Task<AiMatchingResult> CallAsync(Func<CancellationToken, Task<AiMatchingResult>> call, int seconds, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        try { return await call(timeout.Token).WaitAsync(timeout.Token); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { throw new RequestFailure(504, "AI_MATCHING_TIMEOUT"); }
        // Typed AI failures (not configured, unavailable, invalid response) keep their code.
        catch (RequestFailure e) when (e.Status is 502 or 503) { throw; }
        catch { throw new RequestFailure(503, "AI_MATCHING_UNAVAILABLE"); }
    }
}
