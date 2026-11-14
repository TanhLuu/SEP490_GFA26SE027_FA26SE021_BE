using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>
/// Shared matching steps: ranks eligible association members for a business post through the AI Service, revalidates the result
/// against fresh B2B state and stores it as the subject's current recommendation list. An owner request
/// returns the requested top K; the stored list keeps up to <see cref="MatchingLimits.MaxTopK"/>.
/// </summary>
public sealed class MatchingActions(MatchingContextBuilder builder, IB2BMatchingAiClient ai, MatchingLimits limits,
    IRecommendationStore store, IClock clock, ILogger<MatchingActions> logger, IRecommendationNotifier? notifier = null)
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
        // A post without content of its own is not ranked; its list is stored empty so the owner is asked to describe it.
        var result = MatchingText.Meaningful(context.Subject)
            ? await CallAsync(token => ai.RecommendCompaniesForNeedAsync(context, token), ct)
            : new AiMatchingResult(context.TenantId, context.Subject.SubjectType, context.Subject.SubjectId, []);
        var current = await fresh(context.Candidates.Select(x => x.CompanyId).ToArray());
        var view = MatchingResponseValidation.Validate(context, current, result, limits.SupplyPlanCandidates);
        try { await PersistAsync(context, result.RecommendationRunId, view, notify: !interactive, ct); }
        catch (Exception error) when (interactive && error is not OperationCanceledException)
        {
            // The caller still gets its fresh ranking; the background refresh will store the list later.
            logger.LogWarning("Recommendation list for {SubjectType} {SubjectId} was not stored ({Error})",
                context.Subject.SubjectType, context.Subject.SubjectId, error.GetType().Name);
        }
        return view;
    }

    private async Task PersistAsync(MatchingContext context, Guid? runId, RecommendationsView view, bool notify, CancellationToken ct)
    {
        var key = new RecommendationKey(context.Subject.SubjectType, context.Subject.SubjectId, context.TenantId);
        var versions = context.Candidates.ToDictionary(x => x.CompanyId, x => x.SourceVersion);
        var items = view.Items.Select(x => new RecommendedCompany(x.CompanyId, x.LexicalScore, versions[x.CompanyId], x.ScoreKind, x.RelatedPost?.BusinessNeedId,
            context.Candidates.First(c => c.CompanyId == x.CompanyId).Posts?.FirstOrDefault(p => p.BusinessNeedId == x.RelatedPost?.BusinessNeedId)?.SourceVersion)).ToArray();
        var now = clock.UtcNow;
        var fresh = await store.RecordRecommendedAsync(key.SubjectId, items.Select(x => x.CompanyId).ToArray(), now, ct);
        if (!await store.SaveAsync(key, context.Subject.SubjectVersion, context.CandidateSetVersion!, runId, items, now, ct))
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

    private async Task<AiMatchingResult> CallAsync(Func<CancellationToken, Task<AiMatchingResult>> call, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(limits.TimeoutSeconds));
        try { return await call(timeout.Token).WaitAsync(timeout.Token); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { throw new RequestFailure(504, "AI_MATCHING_TIMEOUT"); }
        // Typed AI failures (not configured, unavailable, invalid response) keep their code.
        catch (RequestFailure e) when (e.Status is 502 or 503) { throw; }
        catch { throw new RequestFailure(503, "AI_MATCHING_UNAVAILABLE"); }
    }
}
