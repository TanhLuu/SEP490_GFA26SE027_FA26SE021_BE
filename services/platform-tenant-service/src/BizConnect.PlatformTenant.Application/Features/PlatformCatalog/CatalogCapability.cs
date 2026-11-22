
namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record CatalogCapability(string Code, string Name, string Description, string? Unit, string Consumer, string? FeatureCode = null, bool IsCore = false, bool Required = false, string? GroupTitle = null, string? InputLabel = null, bool RequiresAiModels = false);
