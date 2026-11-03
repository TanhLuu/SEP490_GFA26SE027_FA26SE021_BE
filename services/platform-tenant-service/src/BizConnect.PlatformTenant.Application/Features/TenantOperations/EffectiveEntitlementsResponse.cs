namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public sealed record EffectiveEntitlementsResponse(Guid TenantId, bool TenantOperational, DateTimeOffset EvaluatedAt, IReadOnlyCollection<EffectiveFeatureResponse> Features);
