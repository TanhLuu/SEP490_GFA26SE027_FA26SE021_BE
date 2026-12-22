
using Microsoft.Extensions.Logging;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements;
public sealed class AiEntitlementsActions(IAiEntitlementStore store, IAiEntitlementSettings settings, TimeProvider clock, IAiEntitlementClient client, TenantOperationsActions tenantOperationsActions, ILogger<AiEntitlementsActions>? logger = null)
{
    public async Task<AiEntitlementSnapshot> EvaluateAiEntitlementAsync(Guid tenant, string capability, CancellationToken ct)
    {
        var tenantId = tenant;
        var capabilityCode = capability;
        if (!AiEntitlementRules.FeatureCodes.Contains(capabilityCode))
            throw new ArgumentException("Unsupported AI package capability.");
        var lease = settings.ValiditySeconds;
        if (lease is < 10 or > 3600)
            throw new InvalidOperationException("Invalid AI entitlement validity interval.");
        return await store.InLockAsync(tenantId, async () =>
        {
            var tenants = await store.LockedTenantAsync(tenantId, ct);
            if (tenants.Length == 0)
                throw new NotFoundException("Tenant was not found.");
            var subscriptions = await store.LockedTermsAsync(tenantId, ct);
            await store.FenceDefinitionsAsync(tenantId, capabilityCode, ct);
            var at = clock.GetUtcNow();
            var current = CurrentSubscriptionResolver.Resolve(subscriptions, at);
            PackageAiUsageLimits? aiUsageLimits = null;
            var entitled = false;
            var until = at.AddSeconds(lease);
            if (current is not null)
            {
                var resolved = await tenantOperationsActions.ResolveTenantFeaturesAsync(tenantId, at, ct);
                entitled = resolved.Features.SingleOrDefault(f => f.Code == capabilityCode)?.OperationalEnabled == true;
                if (current.EndsAt is { } end && end < until)
                    until = end;
                var versions = await store.LockedVersionsAsync(current.PlanVersionId, ct);
                // Purchased business limits only; operational settings cannot grant more usage.
                var quotas = await store.QuotasAsync(current.PlanVersionId, ct);
                long? Limit(string code) => quotas.SingleOrDefault(q => q.Quota.Code == code)?.LimitValue is { } limit ? checked((long)limit) : null;
                if (capabilityCode == "ADVANCED_ANALYTICS")
                {
                    aiUsageLimits = Limit("AI_ANALYSES_PER_MONTH") is { } analyses
                        ? new PackageAiUsageLimits(analyses) : null;
                    if (aiUsageLimits is null)
                        entitled = false;
                }

                if (capabilityCode == "AI_ACCESS" && Limit("AI_QUESTIONS_PER_MEMBER_MONTH")is null or 0)
                    entitled = false;
                // B2B matching has no monthly allowance; its own operational capability grants access.
                if (versions.Single().EffectiveTo is { } boundary && boundary > at && boundary < until)
                    until = boundary;
            }

            foreach (var term in subscriptions)
                if (term.StartsAt is { } start && start > at && start < until)
                    until = start;
            var revision = await store.NextRevisionAsync(ct);
            var snapshot = new AiEntitlementSnapshot(tenantId, capabilityCode, entitled, at, until, current?.SubscriptionId, current?.PlanVersionId, revision, at, aiUsageLimits);
            return snapshot;
        }, ct);
    }

    public async Task<AiEntitlementSyncResult> SynchronizeAiEntitlementsAsync(Guid? afterTenant, int size, int maxPages, CancellationToken ct)
    {
        if (size is < 1 or > 200 || maxPages is < 1 or > 100 || afterTenant == Guid.Empty)
            throw new ArgumentException("Invalid reconciliation bounds.");
        var sent = 0;
        var failed = 0;
        var reported = new HashSet<string>();
        for (var page = 0; page < maxPages; page++)
        {
            var tenants = await GetAiTenantPageAsync(afterTenant, size, ct);
            foreach (var tenant in tenants)
            {
                ct.ThrowIfCancellationRequested();
                var stage = "evaluate";
                var feature = "";
                try
                {
                    foreach (var capability in AiEntitlementRules.FeatureCodes)
                    {
                        feature = capability;
                        stage = "evaluate";
                        var snapshot = await EvaluateAiEntitlementAsync(tenant, capability, ct);
                        stage = "send";
                        await client.SendAsync(snapshot, ct);
                    }
                    sent++;
                }
                catch (OperationCanceledException)when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception error)
                {
                    // One warning per failure class per cycle. Never log signed payloads or tenant identifiers.
                    var reason = error.Message switch
                    {
                        "AI_SYNC_REJECTED" or "AI_SYNC_TIMEOUT" or "AI_SYNC_NOT_CONFIGURED" or
                        "AI_SYNC_CONFLICT" or "AI_SYNC_INVALID" or "AI_SYNC_PROFILE_REJECTED" => error.Message,
                        _ => error.GetBaseException().GetType().Name
                    };
                    if (reported.Add($"{stage}/{feature}/{reason}"))
                        logger?.LogWarning("AI lease failure {Stage} {Capability} {Reason}", stage, feature, reason);
                    // One tenant must not starve other leases. The next full cycle
                    // retries it. Report the count without signed-client details.
                    failed++;
                }

                afterTenant = tenant;
            }

            if (tenants.Count < size)
                return new(sent, null, failed);
        }

        return new(sent, afterTenant, failed);
    }

    public Task<IReadOnlyList<Guid>> GetAiTenantPageAsync(Guid? after, int size, CancellationToken ct)
    {
        if (size is < 1 or > 200)
            throw new ArgumentException("Invalid page size.");
        return store.PageAsync(after, size, ct);
    }
}
