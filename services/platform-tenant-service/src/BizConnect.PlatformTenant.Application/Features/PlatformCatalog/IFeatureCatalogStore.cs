using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public interface IFeatureCatalogStore
{
    Task<IReadOnlyList<FeatureDefinition>> GetFeaturesAsync(CatalogStatus? status, CancellationToken cancellationToken);
    Task<FeatureDefinition?> GetFeatureForUpdateAsync(Guid featureId, CancellationToken cancellationToken);
    Task<IReadOnlyList<FeatureDefinition>> GetFeaturesByIdsAsync(IReadOnlyCollection<Guid> featureIds, CancellationToken cancellationToken);
    Task<bool> FeatureCodeExistsAsync(string code, CancellationToken cancellationToken);
    Task<bool> ReferencedAsync(Guid id, CancellationToken ct);
}
