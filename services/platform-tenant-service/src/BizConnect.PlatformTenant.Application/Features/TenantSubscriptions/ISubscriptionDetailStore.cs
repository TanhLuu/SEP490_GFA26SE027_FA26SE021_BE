using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public interface ISubscriptionDetailStore
{
    Task<SubscriptionInstructionRow[]> InstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<OutboxMessage?> InvoiceRequestAsync(Guid subscription, CancellationToken ct);
    Task<AssociationRegistration> RegistrationAsync(Guid tenant, CancellationToken ct);
    Task<string> QuotaCodeAsync(Guid quota, CancellationToken ct);
    Task<bool> NoticeExistsAsync(Guid eventId, CancellationToken ct);
}
