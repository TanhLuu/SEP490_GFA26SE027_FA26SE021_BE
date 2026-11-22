using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record FeatureDefinitionResponse(Guid FeatureId, string Code, string Name, string? Description, CatalogStatus Status);
