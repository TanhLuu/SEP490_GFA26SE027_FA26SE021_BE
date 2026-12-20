using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.SweepRecommendations;

/// <summary>
/// Change detection without hooks in every write path: creates lists for newly eligible subjects and marks a list
/// for refresh when its subject, the association's eligible members (profiles, memberships, scoped posts), the
/// owner's exclusions (blocked/dismissed partners) or its eligibility changed, or when it is older than the max age.
/// </summary>
public sealed class SweepRecommendationsCommandHandler(IRecommendationStore store, IMatchingContextStore matching,
    MatchingLimits limits, IClock clock, RecommendationRefreshOptions options, IMatchingAvailability? availability = null)
    : IRequestHandler<SweepRecommendationsCommand, SweepRecommendationsResult>
{
    public async Task<SweepRecommendationsResult> Handle(SweepRecommendationsCommand request, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var members = new Dictionary<Guid, IReadOnlySet<Guid>>();
        async Task<bool> EligibleAsync(RecommendationKey key, RecommendationSubjectState subject)
        {
            // A post whose delivery window has ended gets no list, and its stored one is refreshed away.
            if (subject.Status != "ACTIVE" || subject.ExpiresAt is null || subject.ExpiresAt <= now ||
                subject.RequiredUntil is { } until && until <= now || subject.OwnerCompanyId is not { } owner) return false;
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
            // AI switched off: AI-verified lists are replaced by basic ones, and basic lists wait for AI to come back.
            var off = availability is not null && await availability.OffAsync(set.Key.TenantId, now, ct);
            if (off && MatchingText.IsVerified(set.CandidateSetVersion))
            {
                dirty.Add(set.Key); continue;
            }
            if (!candidates.TryGetValue(set.Key.TenantId, out var tenantMembers))
                candidates[set.Key.TenantId] = tenantMembers = await matching.TenantCandidatesAsync(set.Key.TenantId, limits, null, ct);
            IReadOnlySet<Guid> excluded = await matching.ExcludedForNeedAsync(set.Subject.OwnerCompanyId!.Value, set.Key.SubjectId, ct);
            excluded = MatchingPolicy.PreferredExclusions(set.Subject.NeedType, tenantMembers, excluded);
            var expected = MatchingText.CandidateSetVersion(tenantMembers, excluded);
            // A basic list of the same candidates stays until it is old enough to retry the AI Service.
            var basicCurrent = set.CandidateSetVersion == MatchingText.BasicVersion(expected) &&
                (off || set.GeneratedAt >= now.AddMinutes(-options.BasicUpgradeMinutes));
            if (expected != set.CandidateSetVersion && !basicCurrent)
            {
                dirty.Add(set.Key); continue;
            }
            // Missing/changed evidence must also refresh older lists whose candidate hash still matches.
            var stored = await store.NeedSetAsync(set.Key.SubjectId, set.Key.TenantId, ct);
            var current = tenantMembers.ToDictionary(x => x.CompanyId);
            if (stored is not null && stored.Items.Any(x => !excluded.Contains(x.CompanyId) &&
                current.TryGetValue(x.CompanyId, out var company) &&
                MatchingEvidence.ExactPost(x.MatchedPostId, x.MatchedPostVersion, set.Subject.NeedType, company.Posts) is null))
                dirty.Add(set.Key);
        }
        return new(created, await store.MarkDirtyAsync(dirty, now, ct));
    }
}
