using MediatR;
namespace BizConnect.B2BNetworking.Application.Matching;

public sealed record GenerateNeedRecommendationsCommand(Guid CompanyId, Guid BusinessNeedId, Guid TenantId, int? TopK = null) : IRequest<RecommendationsView>;
public sealed record GenerateOpportunityRecommendationsCommand(Guid TenantId, Guid OpportunityId, int? TopK = null) : IRequest<RecommendationsView>;
public sealed class GenerateNeedRecommendationsHandler(MatchingWorkflow workflow) : IRequestHandler<GenerateNeedRecommendationsCommand, RecommendationsView>
{
    public Task<RecommendationsView> Handle(GenerateNeedRecommendationsCommand r, CancellationToken ct) => workflow.NeedAsync(r, ct);
}
public sealed class GenerateOpportunityRecommendationsHandler(MatchingWorkflow workflow) : IRequestHandler<GenerateOpportunityRecommendationsCommand, RecommendationsView>
{
    public Task<RecommendationsView> Handle(GenerateOpportunityRecommendationsCommand r, CancellationToken ct) => workflow.OpportunityAsync(r, ct);
}
public static class MatchingResponseValidation
{
    public static RecommendationsView Validate(MatchingContext original, MatchingContext fresh, AiMatchingResult result)
    {
        if (result is null || result.Items is null || result.TenantId != original.TenantId ||
            result.SubjectId != original.Subject.SubjectId || result.SubjectType != original.Subject.SubjectType ||
            result.Items.Count > original.TopK || result.Items.Any(x => x is null || x.CompanyId == Guid.Empty ||
                x.Rank < 1 || !double.IsFinite(x.LexicalScore) || x.LexicalScore < 0) ||
            result.Items.Select(x => x.CompanyId).Distinct().Count() != result.Items.Count ||
            result.Items.Select(x => x.Rank).Distinct().Count() != result.Items.Count)
            throw new RequestFailure(502, "AI_MATCHING_INVALID_RESPONSE");
        var originalIds = original.Candidates.Select(x => x.CompanyId).ToHashSet();
        var allowed = fresh.Candidates.Where(x => originalIds.Contains(x.CompanyId)).ToDictionary(x => x.CompanyId);
        var items = result.Items.Where(x => allowed.ContainsKey(x.CompanyId)).OrderBy(x => x.Rank).Select(x =>
        {
            var company = allowed[x.CompanyId];
            return new CompanyRecommendationView(company.CompanyId, company.DisplayName, company.Description,
                company.Industries, company.Capabilities, x.Rank, x.LexicalScore);
        }).ToArray();
        // Uncontracted explanation text is deliberately not surfaced or used as a ranking input.
        return new(original.TenantId, original.Subject.SubjectType, original.Subject.SubjectId,
            "DETERMINISTIC_LEXICAL", "DEFERRED", items);
    }
}
public sealed class MatchingWorkflow(MatchingContextBuilder builder, IB2BMatchingAiClient ai, MatchingLimits limits)
{
    public async Task<RecommendationsView> NeedAsync(GenerateNeedRecommendationsCommand r, CancellationToken ct)
    {
        var context = await builder.NeedAsync(r.CompanyId, r.BusinessNeedId, r.TenantId, r.TopK, null, ct);
        var result = await CallAsync(token => ai.RecommendCompaniesForNeedAsync(context, token), ct);
        var fresh = await builder.NeedAsync(r.CompanyId, r.BusinessNeedId, r.TenantId, r.TopK, context.Candidates.Select(x => x.CompanyId).ToArray(), ct);
        return MatchingResponseValidation.Validate(context, fresh, result);
    }
    public async Task<RecommendationsView> OpportunityAsync(GenerateOpportunityRecommendationsCommand r, CancellationToken ct)
    {
        var context = await builder.OpportunityAsync(r.TenantId, r.OpportunityId, r.TopK, null, ct);
        var result = await CallAsync(token => ai.RecommendCompaniesForOpportunityAsync(context, token), ct);
        var fresh = await builder.OpportunityAsync(r.TenantId, r.OpportunityId, r.TopK, context.Candidates.Select(x => x.CompanyId).ToArray(), ct);
        return MatchingResponseValidation.Validate(context, fresh, result);
    }
    private async Task<AiMatchingResult> CallAsync(Func<CancellationToken, Task<AiMatchingResult>> call, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(limits.TimeoutSeconds));
        try { return await call(timeout.Token).WaitAsync(timeout.Token); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { throw new RequestFailure(504, "AI_MATCHING_TIMEOUT"); }
        catch (RequestFailure e) when (e.Status == 503 && e.Code == "AI_B2B_MATCHING_CONTRACT_REQUIRED") { throw; }
        catch { throw new RequestFailure(503, "AI_MATCHING_UNAVAILABLE"); }
    }
}

