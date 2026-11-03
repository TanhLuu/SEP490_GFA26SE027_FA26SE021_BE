namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public sealed record EffectiveQuotasResponse(Guid TenantId, bool TenantOperational, DateTimeOffset EvaluatedAt, IReadOnlyCollection<EffectiveQuotaResponse> Quotas);
