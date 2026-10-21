using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Domain;

namespace BizConnect.B2BNetworking.Application.Recommendations;

/// <summary>Recomputes one due list. Runs without an actor; one call per DI scope.</summary>
public sealed class RecommendationRefresher(IRecommendationRepository store, MatchingWorkflow workflow, IB2BPackageAccess package,
    IClock clock, RecommendationRefreshOptions options)
{
    public async Task<bool> ProcessAsync(RecommendationKey key, CancellationToken ct)
    {
        if (!await store.ClaimAsync(key, clock.UtcNow, TimeSpan.FromSeconds(options.LeaseSeconds), ct)) return false;
        try
        {
            bool enabled;
            try { enabled = await package.IsTenantEnabledAsync(key.TenantId, ct); }
            catch (RequestFailure e) { await store.FailAsync(key, e.Code, clock.UtcNow, ct); return true; }
            if (!enabled) { await store.FailAsync(key, "B2B_PACKAGE_DISABLED", clock.UtcNow, ct); return true; }
            await workflow.SystemNeedAsync(key.SubjectId, key.TenantId, ct);
            return true;
        }
        // Evidence changed while ranking: preserve the set and retry instead of deleting its state/history.
        catch (RequestFailure e) when (e.Code == "RECOMMENDATION_CHANGED")
        { await store.FailAsync(key, e.Code, clock.UtcNow, ct); return true; }
        // Not found, closed, out of scope or owner no longer a member: nothing to recommend.
        catch (RequestFailure e) when (e.Status is >= 400 and < 500) { await store.DeleteAsync(key, ct); return true; }
        catch (RequestFailure e) { await store.FailAsync(key, e.Code, clock.UtcNow, ct); return true; }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { await store.FailAsync(key, "RECOMMENDATION_REFRESH_FAILED", clock.UtcNow, ct); return true; }
    }
}

/// <summary>
/// Change detection without hooks in every write path: creates lists for newly eligible subjects and marks a list
/// for refresh when its subject, the association's eligible members (profiles, memberships, scoped posts), the
/// owner's exclusions (blocked/dismissed partners) or its eligibility changed, or when it is older than the max age.
/// </summary>
public sealed class RecommendationMaintenance(IRecommendationRepository store, IMatchingContextRepository matching,
    MatchingLimits limits, IClock clock, RecommendationRefreshOptions options)
{
    public sealed record SweepResult(int Created, int MarkedDirty);

    public async Task<SweepResult> SweepAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var members = new Dictionary<Guid, IReadOnlySet<Guid>>();
        async Task<bool> EligibleAsync(RecommendationKey key, RecommendationSubjectState subject)
        {
            if (subject.Status != "ACTIVE" || subject.ExpiresAt is null || subject.ExpiresAt <= now ||
                subject.OwnerCompanyId is not { } owner) return false;
            if (!members.TryGetValue(key.TenantId, out var active)) members[key.TenantId] = active = await store.ActiveMembersAsync(key.TenantId, ct);
            return active.Contains(owner);
        }

        var create = new List<RecommendationKey>();
        foreach (var missing in await store.MissingSetsAsync(ct))
            if (await EligibleAsync(missing.Key, missing.Subject)) create.Add(missing.Key);
        var created = await store.CreateAsync(create, now, ct);

        var dirty = new List<RecommendationKey>();
        var candidates = new Dictionary<Guid, IReadOnlyList<MatchingCompany>>();
        foreach (var set in await store.VersionsAsync(ct))
        {
            if (set.Dirty) continue;
            if (set.Subject is null || !await EligibleAsync(set.Key, set.Subject) || set.SubjectVersion != set.Subject.Version ||
                set.GeneratedAt is null || set.GeneratedAt < now.AddHours(-options.MaxAgeHours))
            {
                dirty.Add(set.Key); continue;
            }
            if (!candidates.TryGetValue(set.Key.TenantId, out var tenantMembers))
                candidates[set.Key.TenantId] = tenantMembers = await matching.TenantCandidatesAsync(set.Key.TenantId, limits, null, ct);
            IReadOnlySet<Guid> excluded = await matching.ExcludedForNeedAsync(set.Subject.OwnerCompanyId!.Value, set.Key.SubjectId, ct);
            excluded = MatchingPolicy.PreferredExclusions(set.Subject.NeedType, tenantMembers, excluded);
            if (MatchingText.CandidateSetVersion(tenantMembers, excluded) != set.CandidateSetVersion) dirty.Add(set.Key);
        }
        return new(created, await store.MarkDirtyAsync(dirty, now, ct));
    }
}
