using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetAssociationDirectory;
public sealed record GetAssociationDirectoryQuery(string? Search, int Page, int PageSize) : IQuery<PagedResponse<AssociationDirectoryItemResponse>>;
