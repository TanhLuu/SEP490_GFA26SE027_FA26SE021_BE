namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record PackageAiTokenPolicy(int? MaxOutputTokens, long? DailyTotalTokenBudget, long? MonthlyTotalTokenBudget);

// Integration ordering is separate from domain aggregate versions and token budgets.
public sealed record AiEntitlementSnapshot(Guid TenantId, string CapabilityCode, bool IsEntitled,
    DateTimeOffset EffectiveFrom, DateTimeOffset EffectiveUntil, Guid? SourceSubscriptionId,
    Guid? SourcePlanVersionId, long SourceRevision, DateTimeOffset SourceEvaluatedAt, IReadOnlyList<BizConnect.PlatformTenant.Domain.Entities.PlanAiModel>? AiModels = null, PackageAiTokenPolicy? AiTokenPolicy = null);

public interface IAiEntitlementSource
{
    Task<IReadOnlyList<Guid>> PageAsync(Guid? afterTenant, int size, CancellationToken ct);
    Task<AiEntitlementSnapshot> EvaluateAsync(Guid tenantId, CancellationToken ct);
}

public interface IAiEntitlementClient
{
    Task SendAsync(AiEntitlementSnapshot snapshot, CancellationToken ct);
}

public sealed record AiEntitlementSyncResult(int Sent, Guid? NextTenant);

public sealed class AiEntitlementSync(IAiEntitlementSource source, IAiEntitlementClient client)
{
    public const string FeatureCode = "AI_ACCESS";

    public async Task<AiEntitlementSyncResult> RunAsync(Guid? afterTenant, int size, int maxPages, CancellationToken ct)
    {
        if (size is < 1 or > 200 || maxPages is < 1 or > 100 || afterTenant == Guid.Empty)
            throw new ArgumentException("Invalid reconciliation bounds.");
        var sent = 0;
        for (var page = 0; page < maxPages; page++)
        {
            var tenants = await source.PageAsync(afterTenant, size, ct);
            foreach (var tenant in tenants)
            {
                // Evaluation commits before the HTTP call. Failure stops the page;
                // repeating the previous cursor safely evaluates a newer snapshot.
                await client.SendAsync(await source.EvaluateAsync(tenant, ct), ct);
                afterTenant = tenant;
                sent++;
            }
            if (tenants.Count < size) return new(sent, null);
        }
        return new(sent, afterTenant);
    }
}
