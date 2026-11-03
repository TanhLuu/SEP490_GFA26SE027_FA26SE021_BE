namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public interface ICompanySupportRelations
{
    Task<IReadOnlySet<Guid>> TenantIdsAsync(Guid companyId, CancellationToken ct);
}
