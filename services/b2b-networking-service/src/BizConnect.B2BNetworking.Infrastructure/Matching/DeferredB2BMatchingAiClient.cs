using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Matching;
namespace BizConnect.B2BNetworking.Infrastructure.Matching;
// AI Service is not initialized in this checkout. No route/auth/idempotency/sync is invented.
public sealed class DeferredB2BMatchingAiClient : IB2BMatchingAiClient
{
    public Task<AiMatchingResult> RecommendCompaniesForNeedAsync(MatchingContext context, CancellationToken ct) => Unavailable(ct);
    public Task<AiMatchingResult> RecommendCompaniesForOpportunityAsync(MatchingContext context, CancellationToken ct) => Unavailable(ct);
    private static Task<AiMatchingResult> Unavailable(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        throw new RequestFailure(503, "AI_B2B_MATCHING_CONTRACT_REQUIRED");
    }
}

