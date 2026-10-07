using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AssociationDirectory;

public sealed record AssociationDirectoryQuery(
    string? Search,
    int Page,
    int PageSize) : IQuery<PagedResponse<AssociationDirectoryItemResponse>>;
