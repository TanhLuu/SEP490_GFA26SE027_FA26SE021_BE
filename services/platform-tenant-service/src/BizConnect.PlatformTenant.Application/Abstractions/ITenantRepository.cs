using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public sealed record TenantApprovalPersistenceResult(
    AssociationRegistration Registration,
    Tenant Tenant,
    TenantSubscription Subscription,
    bool WasAlreadyApproved);

public sealed record TenantReadResult(Tenant Tenant, Guid? SourceRegistrationId);

public interface ITenantRepository
{
    Task<TenantApprovalPersistenceResult> ApproveRegistrationAsync(
        Guid registrationId,
        Guid reviewerAccountId,
        DateTimeOffset approvedAt,
        TenantDefaults defaults,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<TenantReadResult> Items, int TotalCount)> GetPageAsync(
        TenantStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<TenantReadResult?> GetDetailsAsync(
        Guid tenantId,
        CancellationToken cancellationToken);
}
