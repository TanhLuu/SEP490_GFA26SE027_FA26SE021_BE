using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record UpdatePlatformPlanRequest(string Name, string? Description, CatalogStatus Status, PlanConfigurationRequest? Configuration = null);
