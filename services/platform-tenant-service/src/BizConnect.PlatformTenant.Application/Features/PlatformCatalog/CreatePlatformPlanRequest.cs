using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record CreatePlatformPlanRequest(string? Code, string Name, string? Description, CatalogStatus Status, PlanConfigurationRequest? Configuration = null);
