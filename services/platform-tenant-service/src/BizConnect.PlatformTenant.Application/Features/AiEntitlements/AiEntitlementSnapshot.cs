


namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements;
// Integration ordering is separate from domain aggregate versions and token budgets.
public sealed record AiEntitlementSnapshot(Guid TenantId, string CapabilityCode, bool IsEntitled, DateTimeOffset EffectiveFrom, DateTimeOffset EffectiveUntil, Guid? SourceSubscriptionId, Guid? SourcePlanVersionId, long SourceRevision, DateTimeOffset SourceEvaluatedAt, PackageAiUsageLimits? AiUsageLimits = null);
