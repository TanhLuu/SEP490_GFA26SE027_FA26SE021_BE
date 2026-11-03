using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantAvailability;
public sealed record AssociationAvailabilityView(Guid TenantId, string Status, string? Reason, DateTimeOffset? ChangedAt, long Version);
public sealed record TenantPaymentActivityView(Guid ResourceId, string Status, long Version);
public interface ITenantAvailabilityStore
{
    Task<Tenant?> TenantAsync(Guid tenantId, CancellationToken ct);
    Task<TenantStatusHistory?> LastChangeAsync(Guid tenantId, TenantStatus status, CancellationToken ct);
    Task<bool> LegalApprovedAsync(Guid tenantId, CancellationToken ct);
}
