namespace BizConnect.PlatformTenant.Application.Tenants;

/// <summary>Purchased AI limits sent with the entitlement. Unset values are omitted from the JSON, so a package
/// without the newer capacity quotas keeps exactly the snapshot it had before they existed.</summary>
public sealed record PackageAiUsageLimits(long? AnalysesPerMonth, int? MaxConcurrentRequests = null,
    int? ReservedSlots = null, int? PriorityWeight = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => AnalysesPerMonth is null && MaxConcurrentRequests is null && ReservedSlots is null && PriorityWeight is null;
}

// Integration ordering is separate from domain aggregate versions and token budgets.
public sealed record AiEntitlementSnapshot(Guid TenantId, string CapabilityCode, bool IsEntitled,
    DateTimeOffset EffectiveFrom, DateTimeOffset EffectiveUntil, Guid? SourceSubscriptionId,
    Guid? SourcePlanVersionId, long SourceRevision, DateTimeOffset SourceEvaluatedAt, IReadOnlyList<BizConnect.PlatformTenant.Domain.Entities.PlanAiModel>? AiModels = null, PackageAiUsageLimits? AiUsageLimits = null);

public interface IAiEntitlementSource
{
    Task<IReadOnlyList<Guid>> PageAsync(Guid? afterTenant, int size, CancellationToken ct);
    Task<AiEntitlementSnapshot> EvaluateAsync(Guid tenantId, CancellationToken ct, string capabilityCode = AiEntitlementSync.FeatureCode);
}

public interface IAiEntitlementClient
{
    Task SendAsync(AiEntitlementSnapshot snapshot, CancellationToken ct);
}

public sealed record AiEntitlementSyncResult(int Sent, Guid? NextTenant, int Failed = 0);

public sealed class AiEntitlementSync(IAiEntitlementSource source, IAiEntitlementClient client)
{
    public const string FeatureCode = "AI_ACCESS";
    public static IReadOnlyList<string> FeatureCodes { get; } = Array.AsReadOnly(new[] { FeatureCode, "B2B_NETWORKING", "ADVANCED_ANALYTICS" });

    public async Task<AiEntitlementSyncResult> RunAsync(Guid? afterTenant, int size, int maxPages, CancellationToken ct)
    {
        if (size is < 1 or > 200 || maxPages is < 1 or > 100 || afterTenant == Guid.Empty)
            throw new ArgumentException("Invalid reconciliation bounds.");
        var sent = 0;
        var failed = 0;
        for (var page = 0; page < maxPages; page++)
        {
            var tenants = await source.PageAsync(afterTenant, size, ct);
            foreach (var tenant in tenants)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    foreach (var capability in FeatureCodes)
                        await client.SendAsync(await source.EvaluateAsync(tenant, ct, capability), ct);
                    sent++;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception)
                {
                    // One tenant must not starve other leases. The next full cycle
                    // retries it. Report the count without signed-client details.
                    failed++;
                }
                afterTenant = tenant;
            }
            if (tenants.Count < size) return new(sent, null, failed);
        }
        return new(sent, afterTenant, failed);
    }
}
