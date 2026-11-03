namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements;
/// <summary>Purchased AI limits sent with the entitlement. Unset values are omitted from the JSON, so a package
/// without the newer capacity quotas keeps exactly the snapshot it had before they existed.</summary>
public sealed record PackageAiUsageLimits(long? AnalysesPerMonth, int? MaxConcurrentRequests = null, int? ReservedSlots = null, int? PriorityWeight = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => AnalysesPerMonth is null && MaxConcurrentRequests is null && ReservedSlots is null && PriorityWeight is null;
}

// Integration ordering is separate from domain aggregate versions and token budgets.
public sealed record AiEntitlementSnapshot(Guid TenantId, string CapabilityCode, bool IsEntitled, DateTimeOffset EffectiveFrom, DateTimeOffset EffectiveUntil, Guid? SourceSubscriptionId, Guid? SourcePlanVersionId, long SourceRevision, DateTimeOffset SourceEvaluatedAt, IReadOnlyList<BizConnect.PlatformTenant.Domain.Entities.PlanAiModel>? AiModels = null, PackageAiUsageLimits? AiUsageLimits = null);
public interface IAiEntitlementClient
{
    Task SendAsync(AiEntitlementSnapshot snapshot, CancellationToken ct);
}

public sealed record AiEntitlementSyncResult(int Sent, Guid? NextTenant, int Failed = 0);
