using BizConnect.B2BNetworking.Application.Recommendations;
using BizConnect.B2BNetworking.Domain;
using MediatR;
using Microsoft.Extensions.Logging;
namespace BizConnect.B2BNetworking.Application.Matching;

public sealed record GenerateNeedRecommendationsCommand(Guid CompanyId, Guid BusinessNeedId, Guid TenantId, int? TopK = null) : IRequest<RecommendationsView>;
public sealed class GenerateNeedRecommendationsHandler(MatchingWorkflow workflow) : IRequestHandler<GenerateNeedRecommendationsCommand, RecommendationsView>
{
    public Task<RecommendationsView> Handle(GenerateNeedRecommendationsCommand r, CancellationToken ct) => workflow.NeedAsync(r, ct);
}
public static class MatchingResponseValidation
{
    public static RecommendationsView Validate(MatchingContext original, MatchingContext fresh, AiMatchingResult result)
    {
        if (result is null || result.Items is null || result.TenantId != original.TenantId ||
            result.SubjectId != original.Subject.SubjectId || result.SubjectType != original.Subject.SubjectType ||
            result.Items.Count > original.TopK || result.Items.Any(x => x is null || x.CompanyId == Guid.Empty ||
                x.Rank < 1 || !double.IsFinite(x.LexicalScore) || x.LexicalScore < 0 || x.ScoreKind is not ("LEXICAL_FTS" or "EMBEDDING_COSINE") || (x.ScoreKind == "EMBEDDING_COSINE" && x.LexicalScore > 1)) ||
            result.Items.Select(x => x.CompanyId).Distinct().Count() != result.Items.Count ||
            result.Items.Select(x => x.Rank).Distinct().Count() != result.Items.Count)
            throw new RequestFailure(502, "AI_MATCHING_INVALID_RESPONSE");
        if (fresh.Subject.SubjectVersion != original.Subject.SubjectVersion || fresh.Subject != original.Subject)
            throw new RequestFailure(409, "RECOMMENDATION_CHANGED");
        var originals = original.Candidates.ToDictionary(x => x.CompanyId);
        var allowed = fresh.Candidates.Where(x => originals.ContainsKey(x.CompanyId)).ToDictionary(x => x.CompanyId);
        // A changed/missing post cannot silently become a completed empty list, or acquire a different post's terms.
        if (result.Items.Any(x => allowed.TryGetValue(x.CompanyId, out var company) &&
            (MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, original.Subject.Classification, company.Posts) is null ||
             MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, original.Subject.Classification, originals[x.CompanyId].Posts) is null)))
            throw new RequestFailure(409, "RECOMMENDATION_CHANGED");
        var items = result.Items.Where(x => allowed.TryGetValue(x.CompanyId, out var company)
            && MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, original.Subject.Classification, company.Posts) is not null)
            .OrderBy(x => x.Rank).Select(x =>
        {
            var company = allowed[x.CompanyId];
            var related = MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, original.Subject.Classification, company.Posts);
            return new CompanyRecommendationView(company.CompanyId, company.DisplayName, company.Description,
                company.Industries, x.Rank, x.LexicalScore, x.ScoreKind, MatchingEvidence.View(related),
                TradeConditions.Evaluate(original.Subject.Classification, original.Subject.Trade, original.Subject.UnitName, related));
        }).ToArray();
        // Uncontracted explanation text is deliberately not surfaced or used as a ranking input.
        return new(original.TenantId, original.Subject.SubjectType, original.Subject.SubjectId,
            items.Any(x => x.ScoreKind == "EMBEDDING_COSINE") ? "SEMANTIC_EMBEDDING" : "DETERMINISTIC_LEXICAL", "AVAILABLE", items);
    }
}
/// <summary>
/// Ranks eligible association members for a business post through the AI Service, revalidates the result
/// against fresh B2B state and stores it as the subject's current recommendation list. An owner request
/// returns the requested top K; the stored list keeps up to <see cref="MatchingLimits.MaxTopK"/>.
/// </summary>
public sealed class MatchingWorkflow(MatchingContextBuilder builder, IB2BMatchingAiClient ai, MatchingLimits limits,
    IRecommendationRepository store, IClock clock, ILogger<MatchingWorkflow> logger, IRecommendationNotifier? notifier = null)
{
    public async Task<RecommendationsView> NeedAsync(GenerateNeedRecommendationsCommand r, CancellationToken ct)
    {
        var k = limits.TopK(r.TopK);
        var context = await builder.NeedAsync(r.CompanyId, r.BusinessNeedId, r.TenantId, limits.MaxTopK, null, ct);
        var view = await RunAsync(context, ids => builder.NeedAsync(r.CompanyId, r.BusinessNeedId, r.TenantId, limits.MaxTopK, ids, ct),
            interactive: true, ct);
        return view with { Items = view.Items.Take(k).ToArray() };
    }
    /// <summary>Background refresh of a stored list; eligibility failures surface as 4xx <see cref="RequestFailure"/>.</summary>
    public async Task SystemNeedAsync(Guid need, Guid tenant, CancellationToken ct)
    {
        var context = await builder.SystemNeedAsync(need, tenant, null, ct);
        await RunAsync(context, ids => builder.SystemNeedAsync(need, tenant, ids, ct), interactive: false, ct);
    }
    private async Task<RecommendationsView> RunAsync(MatchingContext context, Func<IReadOnlyCollection<Guid>, Task<MatchingContext>> fresh,
        bool interactive, CancellationToken ct)
    {
        var result = await CallAsync(token => ai.RecommendCompaniesForNeedAsync(context, token), ct);
        var current = await fresh(context.Candidates.Select(x => x.CompanyId).ToArray());
        var view = MatchingResponseValidation.Validate(context, current, result);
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
