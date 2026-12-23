using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public interface IAssociationSupportInbox
{
    Task<IReadOnlyList<SupportRecipient>> RecipientsAsync(IReadOnlySet<Guid> ids, CancellationToken ct);
    Task<SupportRequestData?> GetAsync(Guid tenantId, Guid requestId, CancellationToken ct);
    Task<PagedResponse<SupportRequestListItemResponse>> ListAsync(Guid tenantId, int page, int size, CancellationToken ct);
}
