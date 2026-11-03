using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Queries.GetPage;
public sealed record GetPageQuery(TenantStatus? Status, int Page, int PageSize) : IQuery<PagedResponse<TenantSummaryResponse>>;
