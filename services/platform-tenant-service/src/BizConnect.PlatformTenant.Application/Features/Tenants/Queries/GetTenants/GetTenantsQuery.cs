using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenants;
public sealed record GetTenantsQuery(TenantStatus? Status, int Page, int PageSize, string? Search = null) : IQuery<PagedResponse<TenantSummaryResponse>>;
