using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record UpdateFeatureDefinitionRequest(string Name, string? Description, CatalogStatus Status);
