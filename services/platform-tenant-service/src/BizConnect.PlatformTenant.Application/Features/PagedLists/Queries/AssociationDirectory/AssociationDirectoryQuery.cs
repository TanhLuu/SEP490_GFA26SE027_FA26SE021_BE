using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AssociationDirectory;
public sealed record AssociationDirectoryQuery(string? Search, int Page, int PageSize) : IQuery<PagedResponse<AssociationDirectoryItemResponse>>;
