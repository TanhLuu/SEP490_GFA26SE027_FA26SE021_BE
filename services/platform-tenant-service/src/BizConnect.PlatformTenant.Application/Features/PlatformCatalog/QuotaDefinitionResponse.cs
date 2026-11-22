
namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record QuotaDefinitionResponse(Guid QuotaId, string Code, string Name, string Unit, string? Description);
