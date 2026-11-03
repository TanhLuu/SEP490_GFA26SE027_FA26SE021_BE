using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public interface IQuotaCatalogStore
{
    Task<IReadOnlyList<QuotaDefinition>> GetQuotasAsync(CancellationToken cancellationToken);
    Task<QuotaDefinition?> GetQuotaForUpdateAsync(Guid quotaId, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotaDefinition>> GetQuotasByIdsAsync(IReadOnlyCollection<Guid> quotaIds, CancellationToken cancellationToken);
    Task<bool> QuotaCodeExistsAsync(string code, CancellationToken cancellationToken);
    Task<bool> ReferencedAsync(Guid id, CancellationToken ct);
}
