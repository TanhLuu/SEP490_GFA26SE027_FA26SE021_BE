using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenants;
/// <param name="Statuses">Associations in any of these statuses; empty means all.</param>
public sealed record GetTenantsQuery(IReadOnlyCollection<TenantStatus> Statuses, int Page, int PageSize, string? Search = null) : IQuery<PagedResponse<TenantSummaryResponse>>;
