
namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public sealed record EffectiveQuotaResponse(Guid QuotaId, string Code, string Name, string Unit, decimal LimitValue, string Source);
