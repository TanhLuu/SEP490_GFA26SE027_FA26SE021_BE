
namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record PlanVersionQuotaResponse(Guid QuotaId, string Code, string Name, string Unit, decimal LimitValue);
