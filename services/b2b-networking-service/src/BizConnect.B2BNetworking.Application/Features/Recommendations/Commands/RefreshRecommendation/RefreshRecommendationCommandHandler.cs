using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.RefreshRecommendation;

/// <summary>Recomputes one due list. Runs without an actor; one command per DI scope.</summary>
public sealed class RefreshRecommendationCommandHandler(IRecommendationStore store, MatchingActions matching, IB2BPackageAccess package,
    IClock clock, RecommendationRefreshOptions options, ILogger<RefreshRecommendationCommandHandler>? logger = null)
    : IRequestHandler<RefreshRecommendationCommand, bool>
{
    public async Task<bool> Handle(RefreshRecommendationCommand request, CancellationToken ct)
    {
        var key = request.Key;
        if (!await store.ClaimAsync(key, clock.UtcNow, TimeSpan.FromSeconds(options.LeaseSeconds), ct)) return false;
        try
        {
            bool enabled;
            try { enabled = await package.IsTenantEnabledAsync(key.TenantId, ct); }
            catch (RequestFailure e) { await store.FailAsync(key, e.Code, clock.UtcNow, ct); return true; }
            if (!enabled) { await store.FailAsync(key, "B2B_PACKAGE_DISABLED", clock.UtcNow, ct); return true; }
            await matching.SystemNeedAsync(key.SubjectId, key.TenantId, ct);
            return true;
        }
        // Evidence changed while ranking: preserve the set and retry instead of deleting its state/history.
        catch (RequestFailure e) when (e.Code == "RECOMMENDATION_CHANGED")
        { await store.FailAsync(key, e.Code, clock.UtcNow, ct); return true; }
        // Not found, closed, out of scope or owner no longer a member: nothing to recommend.
        catch (RequestFailure e) when (e.Status is >= 400 and < 500) { await store.DeleteAsync(key, ct); return true; }
        catch (RequestFailure e) { await store.FailAsync(key, e.Code, clock.UtcNow, ct); return true; }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            logger?.LogError(error, "Recommendation refresh for {SubjectType} {SubjectId} failed", key.SubjectType, key.SubjectId);
            await store.FailAsync(key, "RECOMMENDATION_REFRESH_FAILED", clock.UtcNow, ct);
            return true;
        }
    }
}
