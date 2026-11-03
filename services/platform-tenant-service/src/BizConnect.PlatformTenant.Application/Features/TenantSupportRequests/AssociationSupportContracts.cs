using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
public sealed record SupportRecipient(Guid TenantId, string DisplayName);
public interface ICompanySupportRelations
{
    Task<IReadOnlySet<Guid>> TenantIdsAsync(Guid companyId, CancellationToken ct);
}

public interface IAssociationSupportInbox
{
    Task<IReadOnlyList<SupportRecipient>> RecipientsAsync(IReadOnlySet<Guid> ids, CancellationToken ct);
    Task<SupportRequestResponse?> GetAsync(Guid tenantId, Guid requestId, CancellationToken ct);
    Task<PagedResponse<BizConnect.PlatformTenant.Application.Features.PagedLists.SupportRequestListItemResponse>> ListAsync(Guid tenantId, int page, int size, CancellationToken ct);
}
