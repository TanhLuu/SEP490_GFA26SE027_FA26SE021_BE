using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantAccess;
public interface ITenantPolicyStore
{
    Task<T> InSnapshotAsync<T>(Func<Task<T>> work, CancellationToken ct);
    Task<Tenant?> TenantAsync(Guid id, CancellationToken ct);
    Task<TenantSubscription[]> TermsAsync(Guid id, bool activeOnly, CancellationToken ct);
}
